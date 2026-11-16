using System;
using UnityEngine;
using RobotHub.Hardware;

namespace RobotHub.Robots.Spot
{
    [Serializable] public sealed class ManualControlProfile
    {
        public float linear=.35f, lateral=.25f, angular=.5f;
        public string identity="";
        public bool reviewed;
        public bool Matches(HardwareMotionProfile p) => reviewed && p!=null && identity==p.expected_serial+"/"+p.expected_version &&
            linear>0 && linear<=.5f && lateral>0 && lateral<=.35f && angular>0 && angular<=.75f;
    }
    public sealed class ManualSession : IManagedSession
    {
        public SessionContext Context { get; }
        public HardwareSession Hardware { get; }
        public bool Armed, Preparing, Standing=true;
        public bool Ready => Hardware==null ? Standing : Hardware.CanManualDrive;
        public bool CanPlayDance => !cancelled && !Preparing && !pendingSit && !Velocity.Moving &&
            !zeroPending && Hardware?.CanPlayDance==true;
        public float X { get; private set; }
        public float Y { get; private set; }
        public float Heading { get; private set; }
        public DriveVector Velocity { get; private set; }
        public string Feedback => Hardware!=null ? (!string.IsNullOrEmpty(Hardware.FailureDetail) ? Hardware.FailureDetail : Hardware.Feedback) : (Standing ? "Simulation ready" : "Simulation seated");
        readonly ManualControlProfile limits;
        bool cancelled,disposed,standRequested,pendingSit;
        double lastSend;
        public ManualSession(SessionContext context,HardwareSession hardware=null,ManualControlProfile limits=null) {
            if(context.RobotId!="spot" || context.ApplicationId!="manual-control" || (context.Backend==Backend.Hardware)!=(hardware!=null)) throw new ArgumentException("Manual context mismatch.");
            Context=context;Hardware=hardware;this.limits=limits ?? new ManualControlProfile();
        }
        public void Update(float elapsed,double clock,DriveVector axes) {
            Hardware?.Poll();
            if(pendingSit && Hardware!=null && !cancelled && Hardware.ManualSit()) pendingSit=false;
            if(Preparing && Hardware!=null) {
                if(Hardware.CanAcquire) Hardware.Acquire();
                else if(Hardware.CanPowerOn) Hardware.PowerOn();
                else if(Hardware.CanMove && !standRequested) { standRequested=Hardware.Execute("stand"); }
                if(Hardware.CanManualDrive || !string.IsNullOrEmpty(Hardware.FailureDetail)) Preparing=false;
            }
            Velocity=!cancelled && !pendingSit && Armed && Ready ? axes : default;
            if(Hardware!=null) {
                if(!Velocity.Moving && lastMoving) zeroPending=true;
                if((Velocity.Moving && clock-lastSend>=.1) || zeroPending) {
                    if(Hardware.CanManualDrive && Hardware.ManualDrive(Velocity.Forward*limits.linear,Velocity.Left*limits.lateral,Velocity.Turn*limits.angular)) zeroPending=false;
                    lastSend=clock;
                }
            } else {
                float dt=Mathf.Clamp(elapsed,0,.1f),angle=Heading*Mathf.Deg2Rad;
                X+=(Mathf.Cos(angle)*Velocity.Forward*limits.linear-Mathf.Sin(angle)*Velocity.Left*limits.lateral)*dt;
                Y+=(Mathf.Sin(angle)*Velocity.Forward*limits.linear+Mathf.Cos(angle)*Velocity.Left*limits.lateral)*dt;
                Heading+=Velocity.Turn*limits.angular*Mathf.Rad2Deg*dt;
            }
            lastMoving=Velocity.Moving;
        }
        bool lastMoving,zeroPending;
        public void Prepare() { standRequested=false;Preparing=true; }
        public bool PlayDance(bool fun=false) => CanPlayDance && Hardware.PlayDance(fun);
        public void Sit() { if(Hardware?.DanceActive==true) return;Armed=false;Velocity=default;if(Hardware==null) Standing=false;else pendingSit=true; }
        public void Stand() { Armed=false;if(Hardware==null) Standing=true;else Hardware.Execute("stand"); }
        public void CancelPending() { cancelled=true;Armed=false;Preparing=false;pendingSit=false;Velocity=default;Hardware?.CancelPending(); }
        public bool TryStop() { Armed=false;return Hardware?.TryStop() ?? true; }
        public bool TryCleanup() => Hardware?.TryCleanup() ?? true;
        public void Dispose() { if(disposed)return;if(Hardware!=null && !Hardware.TryCleanup())throw new InvalidOperationException("Manual cleanup unresolved.");disposed=true; }
    }
}

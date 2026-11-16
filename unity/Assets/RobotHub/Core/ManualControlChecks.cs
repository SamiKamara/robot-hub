using System;
using System.Linq;
using RobotHub.Robots.Spot;

namespace RobotHub
{
    public static class ManualControlChecks
    {
        static void Check(bool condition,string message) { if(!condition)throw new Exception("Manual control: "+message); }
        public static void Run() {
            var catalog=ProductionCatalog.Create();
            Check(catalog.ForRobot("spot").Count()==2 && catalog.ForRobot("spot").Any(a=>a.Id=="manual-control"),"separate catalog utility");
            var gate=new ManualInputGate();var full=DriveVector.From(1,1,1);
            Check(Math.Abs(Math.Sqrt(full.Forward*full.Forward+full.Left*full.Left)-1)<.001 && full.Left<0 && full.Turn<0,"normalization and robot-frame signs");
            Check(!gate.Sample(ManualSource.Keyboard,full,true,true).Moving,"held input at startup");
            gate.Sample(ManualSource.Mouse,default,true,true);
            Check(gate.Sample(ManualSource.Keyboard,full,true,true).Moving,"first directional press moves without a modifier");
            Check(!gate.Sample(ManualSource.Xbox,full,true,true).Moving,"source change during motion requires neutral");
            gate.Sample(ManualSource.Xbox,default,true,true);
            Check(gate.Sample(ManualSource.Xbox,full,true,true).Moving,"stick moves without a modifier");
            Check(!gate.Sample(ManualSource.Xbox,full,true,false).Moving && gate.NeutralRequired,"focus loss");
            Check(!gate.Sample(ManualSource.Xbox,full,true,true).Moving,"focus return held stick");
            gate.Sample(ManualSource.Touch,default,true,true);
            Check(gate.Overlay && gate.Sample(ManualSource.Touch,full,true,true).Moving,"touch overlay and input");
            Check(!gate.Sample(ManualSource.Touch,default,true,true).Moving,"releasing touch yields neutral");
            gate.Sample(ManualSource.Keyboard,default,true,true);Check(!gate.Overlay,"automatic overlay dismissal");
            Check(ManualInputGate.Deadzone(.17f)==0 && ManualInputGate.Deadzone(-1)==-1,"controller jitter deadzone");
            var context=new SessionContext("spot","manual-control","preview",Backend.Simulated);
            var manual=new ManualSession(context);manual.Armed=true;
            manual.Update(.1f,1,DriveVector.From(1,0,0));Check(manual.X>0,"simulated forward motion");
            manual.Sit();float prior=manual.X;manual.Armed=true;manual.Update(.1f,2,full);Check(manual.X==prior,"seated refusal");
            manual.Stand();manual.Armed=true;manual.Update(.1f,3,full);Check(manual.Heading<0,"simulated yaw");
            manual.CancelPending();prior=manual.X;manual.Armed=true;manual.Update(.1f,4,full);Check(manual.X==prior,"late input after stop");
            Check(manual.TryStop() && manual.TryCleanup(),"simulation lifecycle");
        }
    }
}

using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RobotHub.Robots.Spot
{
    public enum ManualSource { None, Keyboard, Xbox, Touch, Mouse }
    public struct DriveVector
    {
        public float Forward, Left, Turn;
        public bool Moving => Mathf.Abs(Forward)+Mathf.Abs(Left)+Mathf.Abs(Turn)>.001f;
        public static DriveVector From(float forward,float right,float clockwise,float speed=1) {
            var xy=Vector2.ClampMagnitude(new Vector2(forward,-right),1);
            return new DriveVector { Forward=xy.x*speed,Left=xy.y*speed,Turn=-Mathf.Clamp(clockwise,-1,1)*speed };
        }
    }
    // Stop on neutral or lost focus. Switching devices during motion requires
    // neutral before taking input from the new device.
    public sealed class ManualInputGate
    {
        public ManualSource Source { get; private set; }
        public bool NeutralRequired { get; private set; }=true;
        public bool Overlay => Source==ManualSource.Touch;
        bool moving;
        public void Reset() { NeutralRequired=true;moving=false; }
        public DriveVector Sample(ManualSource source,DriveVector axes,bool armed,bool focused) {
            if(source!=Source && moving) Reset();
            Source=source;
            if(!armed || !focused) { Reset();return default; }
            if(NeutralRequired && axes.Moving) return default;
            NeutralRequired=false;
            moving=axes.Moving;
            return axes;
        }
        public static float Deadzone(float value) => Mathf.Abs(value)<=.18f ? 0 :
            Mathf.Sign(value)*Mathf.Clamp01((Mathf.Abs(value)-.18f)/.82f);
    }
    // Windows XInput avoids importing Revola's licensed Rewired/Steam packages.
    public static class XboxInput
    {
        public const ushort Start=0x10, Back=0x20, A=0x1000, B=0x2000, X=0x4000, Y=0x8000;
        [StructLayout(LayoutKind.Sequential)] struct Pad { public ushort buttons;public byte lt,rt;public short lx,ly,rx,ry; }
        [StructLayout(LayoutKind.Sequential)] struct State { public uint packet;public Pad pad; }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index,out State state);
        public static bool Read(ref int slot,out DriveVector axes,out ushort buttons) {
            axes=default;buttons=0;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try {
                // Keep the selected device until unplugged; no silent takeover by another pad.
                State state;
                if(slot>=0) { if(XInputGetState((uint)slot,out state)!=0) { slot=-1;return false; } }
                else { for(slot=0;slot<4;slot++) if(XInputGetState((uint)slot,out state)==0) break;
                    if(slot==4) { slot=-1;return false; }
                    XInputGetState((uint)slot,out state);
                }
                buttons=state.pad.buttons;
                axes=DriveVector.From(ManualInputGate.Deadzone(state.pad.ly/32767f),ManualInputGate.Deadzone(state.pad.lx/32767f),ManualInputGate.Deadzone(state.pad.rx/32767f));
                return true;
            } catch(DllNotFoundException) { slot=-1; } catch(EntryPointNotFoundException) { slot=-1; }
#endif
            return false;
        }
    }
}

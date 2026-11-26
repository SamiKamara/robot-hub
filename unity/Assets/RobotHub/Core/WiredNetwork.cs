using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace RobotHub.Hardware
{
    [Serializable] public sealed class WiredInterface
    {
        public string address,mask;
        public int index;
        public string[] neighbours=Array.Empty<string>();
    }
    [Serializable] public sealed class HardwareNetworkPlan
    {
        public bool ethernet_first;
        public bool physical_link;
        public string ethernet_host="";
        public WiredInterface[] interfaces=Array.Empty<WiredInterface>();
        [NonSerialized] internal bool refreshInventory;
    }
    // Local inventory only. The selected bridge performs bounded read-only robot
    // verification on explicit Connect/Start, never from a menu or ordinary test.
    public static class WiredNetwork
    {
        // The bridge waits up to 120 seconds, then may still read the saved endpoint.
        internal const double ReachyStartupTimeout = 130;

        internal static bool WaitForReachy(string robot, HardwareNetworkPlan plan) =>
            robot == "reachy" && plan?.ethernet_first == true &&
            (plan.physical_link || plan.interfaces.Length > 0 || !string.IsNullOrEmpty(plan.ethernet_host));

        internal static void RefreshReachyStartup(HardwareConnection connection, string generation, IHardwareTransport transport, double now, ref double nextRefresh)
        {
            if (connection.networkPlan?.refreshInventory != true || now < nextRefresh) return;
            nextRefresh = now + 3;
            transport.Send(new HardwareRequest { op="network_update", generation=generation, network=Capture(connection) });
        }

        public static bool IsPhysicalEthernet(NetworkInterfaceType type,string description,bool up)
        {
            bool wired=type==NetworkInterfaceType.Ethernet || type==NetworkInterfaceType.GigabitEthernet ||
                type==NetworkInterfaceType.FastEthernetFx || type==NetworkInterfaceType.FastEthernetT;
            string text=(description ?? "").ToLowerInvariant();
            return up && wired && !new[]{"virtual","vpn","wintun","hyper-v","vmware","loopback","tap-windows"}.Any(text.Contains);
        }
        public static HardwareNetworkPlan Capture(HardwareConnection connection)
        {
            var plan=new HardwareNetworkPlan { ethernet_first=connection.prefer_ethernet,ethernet_host=connection.ethernet_host?.Trim() ?? "",refreshInventory=true };
            if(!plan.ethernet_first) return plan;
            var interfaces=new List<WiredInterface>();
            try {
                foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()) {
                    if(!IsPhysicalEthernet(adapter.NetworkInterfaceType,adapter.Name+" "+adapter.Description,adapter.OperationalStatus==OperationalStatus.Up)) continue;
                    plan.physical_link=true;
                    try {
                        var ip=adapter.GetIPProperties();var v4=ip.GetIPv4Properties();
                        if(v4==null) continue;
                        foreach(var address in ip.UnicastAddresses) {
                            if(address.Address.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(address.Address) || address.IPv4Mask==null) continue;
                            interfaces.Add(new WiredInterface { address=address.Address.ToString(),mask=address.IPv4Mask.ToString(),index=v4.Index });
                        }
                    } catch(NetworkInformationException) { }
                }
                AddNeighbours(interfaces);
            } catch(NetworkInformationException) { }
            plan.interfaces=interfaces.Take(16).ToArray();return plan;
        }
        [DllImport("iphlpapi.dll")] static extern uint GetIpNetTable(IntPtr table,ref uint size,bool order);
        static void AddNeighbours(List<WiredInterface> interfaces)
        {
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT || interfaces.Count==0) return;
            IntPtr memory=IntPtr.Zero;
            try {
                uint size=0;GetIpNetTable(IntPtr.Zero,ref size,false);
                if(size<4 || size>1048576) return;
                memory=Marshal.AllocHGlobal((int)size);
                if(GetIpNetTable(memory,ref size,false)!=0) return;
                int rows=Marshal.ReadInt32(memory);
                var values=new Dictionary<int,List<string>>();
                for(int row=0;row<rows && 4+(row+1)*24<=size;row++) {
                    var pointer=IntPtr.Add(memory,4+row*24);
                    int index=Marshal.ReadInt32(pointer),kind=Marshal.ReadInt32(pointer,20);
                    if(kind!=3 && kind!=4) continue;
                    if(!values.TryGetValue(index,out var peers)) values[index]=peers=new List<string>();
                    if(peers.Count<64) peers.Add(new IPAddress(BitConverter.GetBytes(Marshal.ReadInt32(pointer,16))).ToString());
                }
                foreach(var item in interfaces) if(values.TryGetValue(item.index,out var peers)) item.neighbours=peers.Distinct().ToArray();
            } catch(DllNotFoundException) { } catch(EntryPointNotFoundException) { }
            finally { if(memory!=IntPtr.Zero) Marshal.FreeHGlobal(memory); }
        }
        public static string Display(HardwareEvent data)
        {
            switch(data.result) {
                case "CheckingEthernet": return "Checking active Ethernet for the selected robot before the saved endpoint.";
                case "WaitingForReachyEthernet": return "Waiting up to two minutes for Reachy's wired IPv4 address and joint positions. STOP cancels the connection.";
                case "EthernetSelected": return "Ethernet robot verified: "+SafeEndpoint(data.network_endpoint)+". This session stays on the selected wired route.";
                case "EthernetUnavailable": return "Ethernet has no verified robot; using the saved endpoint. Check cable, robot power and matching Ethernet IPv4 settings.";
                case "ReachyWiredUnavailable": return "Configured Reachy Ethernet endpoint unavailable. Check robot power, the cable and compatible Ethernet IPv4 addresses, then start again.";
                case "NoEthernet": return "No active Ethernet IPv4 link; using the saved endpoint.";
                case "SavedEndpoint": return "Using the saved endpoint; automatic Ethernet priority is off.";
                case "AmbiguousEthernet": return "Multiple matching robots were found on Ethernet. Set the intended Ethernet endpoint before connecting.";
                case "EthernetTimeout": return "Ethernet search timed out. Set an Ethernet endpoint override or retry; no robot was selected by race.";
                default: return "";
            }
        }
        static string SafeEndpoint(string text) => text!=null && text.Length<=256 && text.All(c=>char.IsLetterOrDigit(c) || c=='.' || c==':' || c=='-') ? text : "selected robot";
    }
}

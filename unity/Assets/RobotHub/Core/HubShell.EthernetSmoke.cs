using System;
using System.Collections;
using System.IO;
using RobotHub.Hardware;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        IEnumerator EthernetSmoke()
        {
            var args=Environment.GetCommandLineArgs();int python=Array.IndexOf(args,"--bridge-python");
            if(python<0) throw new Exception("Explicit SDK-double Python runtime required.");
            string root=Path.GetDirectoryName(Application.dataPath);
            var modes=new[]{"wired","no-cable","no-match","ambiguous","route-loss","boot-retry","cancel-boot",
                "pinned-late-cable","pinned-no-match"};
            foreach(string robot in new[]{"reachy","spot"}) foreach(string mode in modes) {
                bool pinned=mode.StartsWith("pinned-",StringComparison.Ordinal);
                bool coldBoot=mode=="boot-retry" || mode=="cancel-boot" || mode=="pinned-late-cable";
                if((coldBoot || pinned) && robot!="reachy") continue;
                navigation.ChangeRobot();navigation.SelectRobot(robot);navigation.SelectApplication(robot=="reachy" ? "personal-trainer":"exercise-trainer");navigation.SelectBackend(Backend.Hardware);
                var config=new HardwareConnection {instance="synthetic",host=mode,python=args[python+1]};
                var addresses=new[]{new WiredInterface {
                    address=robot=="reachy" ? "169.254.42.2":"10.0.0.2",mask=robot=="reachy" ? "255.255.0.0":"255.255.255.0",index=3,
                    neighbours=robot=="reachy" ? new[]{"169.254.42.3"}:new[]{"10.0.0.4"} }};
                config.networkPlan=new HardwareNetworkPlan {ethernet_first=true,physical_link=mode!="no-cable" && mode!="pinned-late-cable",
                    ethernet_host=pinned ? "169.254.42.1:50055" : "",
                    interfaces=mode=="no-cable" || coldBoot ? Array.Empty<WiredInterface>() : addresses };
                var context=new SessionContext(robot,navigation.Application.Id,config.instance,Backend.Hardware);
                var transport=new HardwareProcessTransport(Path.Combine(root,"TestServices/ethernet_fixture.py"));
                coordinator.Start(()=>new HardwareSession(context,config,transport,()=>Time.realtimeSinceStartupAsDouble));
                hardwareSession.Start("synthetic","synthetic");var owned=hardwareSession;
                double deadline=Time.realtimeSinceStartupAsDouble+12;
                if(coldBoot) {
                    while(!owned.NetworkStatus.Contains("Waiting up to two minutes") && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                    if(!owned.NetworkStatus.Contains("Waiting up to two minutes") || !string.IsNullOrEmpty(owned.Summary))
                        throw new Exception("Reachy did not wait for wired IPv4 during boot.");
                    if(mode!="cancel-boot") transport.Send(new HardwareRequest { op="network_update",generation=context.Generation.ToString("N"),
                        network=new HardwareNetworkPlan { ethernet_first=true,physical_link=true,interfaces=addresses } });
                }
                if(mode!="cancel-boot")
                    while(string.IsNullOrEmpty(owned.Summary) && string.IsNullOrEmpty(owned.FailureDetail) && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                if(mode=="route-loss") {
                    while(string.IsNullOrEmpty(owned.FailureDetail) && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                    if(string.IsNullOrEmpty(owned.FailureDetail)) throw new Exception("Route loss silently kept the connection ready.");
                }
                else if(mode=="pinned-no-match") {
                    if(string.IsNullOrEmpty(owned.FailureDetail) || !string.IsNullOrEmpty(owned.Summary) ||
                        !owned.NetworkStatus.Contains("Configured Reachy Ethernet endpoint unavailable"))
                        throw new Exception("Pinned Reachy startup did not fail without fallback.");
                }
                else if(mode=="ambiguous") {
                    if(string.IsNullOrEmpty(owned.FailureDetail) || !owned.NetworkStatus.Contains("Multiple matching")) throw new Exception("Ambiguous Ethernet selected a robot.");
                }
                else if(mode!="cancel-boot") {
                    string expected=mode=="boot-retry" ? "Ethernet robot verified: 169.254.42.7:50055" :
                        mode=="pinned-late-cable" ? "Ethernet robot verified: 169.254.42.1:50055" :
                        mode=="wired" ? "Ethernet robot verified" : mode=="no-cable" ? "No active Ethernet" : "no verified robot";
                    if(string.IsNullOrEmpty(owned.Summary) || !owned.NetworkStatus.Contains(expected)) throw new Exception("Ethernet selection/fallback failed: "+robot+"/"+mode+" "+owned.NetworkStatus+" "+owned.FailureDetail);
                }
                if(owned.CanMove || owned.CanAcquire) throw new Exception("Discovery alone admitted physical control.");
                bool ended=EndSimulation();deadline=Time.realtimeSinceStartupAsDouble+10;
                while(!ended && Time.realtimeSinceStartupAsDouble<deadline) {yield return null;ended=EndSimulation();}
                if(!ended) throw new Exception("Ethernet diagnostic cleanup failed: "+robot+"/"+mode+" "+owned.Feedback);
                Debug.Log("HUB_ETHERNET_CASE_PASS: "+robot+"/"+mode);
            }
            Debug.Log("HUB_ETHERNET_PASS: both bridges, endpoint priority/fallback/ambiguity/route-loss, Reachy cold boot/name discovery and STOP, managed transport and read-only cleanup; sockets disabled.");
        }
    }
}

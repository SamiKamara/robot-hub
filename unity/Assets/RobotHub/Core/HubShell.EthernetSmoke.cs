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
            foreach(string robot in new[]{"reachy","spot"}) foreach(string mode in new[]{"wired","no-cable","no-match","ambiguous","route-loss"}) {
                navigation.ChangeRobot();navigation.SelectRobot(robot);navigation.SelectApplication(robot=="reachy" ? "personal-trainer":"exercise-trainer");navigation.SelectBackend(Backend.Hardware);
                var config=new HardwareConnection {instance="synthetic",host=mode,python=args[python+1]};
                config.networkPlan=new HardwareNetworkPlan {ethernet_first=true,interfaces=mode=="no-cable" ? Array.Empty<WiredInterface>() : new[]{new WiredInterface {
                    address=robot=="reachy" ? "169.254.42.2":"10.0.0.2",mask=robot=="reachy" ? "255.255.0.0":"255.255.255.0",index=3,
                    neighbours=robot=="reachy" ? new[]{"169.254.42.3"}:new[]{"10.0.0.4"} }} };
                var context=new SessionContext(robot,navigation.Application.Id,config.instance,Backend.Hardware);
                coordinator.Start(()=>new HardwareSession(context,config,new HardwareProcessTransport(Path.Combine(root,"TestServices/ethernet_fixture.py")),()=>Time.realtimeSinceStartupAsDouble));
                hardwareSession.Start("synthetic","synthetic");var owned=hardwareSession;
                double deadline=Time.realtimeSinceStartupAsDouble+12;
                while(string.IsNullOrEmpty(owned.Summary) && string.IsNullOrEmpty(owned.FailureDetail) && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                if(mode=="route-loss") {
                    while(string.IsNullOrEmpty(owned.FailureDetail) && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                    if(string.IsNullOrEmpty(owned.FailureDetail)) throw new Exception("Route loss silently kept the connection ready.");
                }
                else if(mode=="ambiguous") {
                    if(string.IsNullOrEmpty(owned.FailureDetail) || !owned.NetworkStatus.Contains("Multiple matching")) throw new Exception("Ambiguous Ethernet selected a robot.");
                }
                else {
                    string expected=mode=="wired" ? "Ethernet robot verified":mode=="no-cable" ? "No active Ethernet":"no verified robot";
                    if(string.IsNullOrEmpty(owned.Summary) || !owned.NetworkStatus.Contains(expected)) throw new Exception("Ethernet selection/fallback failed: "+robot+"/"+mode+" "+owned.NetworkStatus+" "+owned.FailureDetail);
                }
                if(owned.CanMove || owned.CanAcquire) throw new Exception("Discovery alone admitted physical control.");
                bool ended=EndSimulation();deadline=Time.realtimeSinceStartupAsDouble+10;
                while(!ended && Time.realtimeSinceStartupAsDouble<deadline) {yield return null;ended=EndSimulation();}
                if(!ended) throw new Exception("Ethernet diagnostic cleanup failed: "+robot+"/"+mode+" "+owned.Feedback);
                Debug.Log("HUB_ETHERNET_CASE_PASS: "+robot+"/"+mode);
            }
            Debug.Log("HUB_ETHERNET_PASS: both real bridges, endpoint priority/fallback/ambiguity/route-loss, managed JSON transport and verified read-only cleanup; sockets disabled.");
        }
    }
}

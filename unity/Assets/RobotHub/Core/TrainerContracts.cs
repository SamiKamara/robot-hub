using System;
using System.Collections.Generic;
using UnityEngine;
using RobotHub.Simulation;

namespace RobotHub
{
    // No simulation clock, pose interpolation or visual is required by a trainer.
    public interface ITrainerAdapter : IRobotSession
    {
        bool Accepting { get; }
        double Clock { get; }
        IReadOnlyList<SimulationCommand> Commands { get; }
        bool Pause();
        bool Resume();
        bool Skip();
    }
    public interface ISpeechGestureMotion
    {
        bool SpeechGestureBusy { get; }
        bool BeginSpeechGesture();
        void RenewSpeechGesture();
        void EndSpeechGesture();
    }
    public interface ITrainerRuntime
    {
        SessionContext Context { get; }
        ITrainerAdapter TrainerAdapter { get; }
        CommandGateway Gateway { get; }
        FixtureDialogue Dialogue { get; }
        SessionVoice Voice { get; }
        void EnableVoice(IAudioProvider audio,bool automatic=false,ISpeechOutput outputDevice=null,IAudioInput inputDevice=null);
        void DisableVoice();
    }
}

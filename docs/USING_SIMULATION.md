# Use Robot Hub in simulation

Both trainers run on Windows x64 without a robot, Unity, Python or an OpenAI key. Use **Local fixture** to try English typed commands while offline. The fixture recognizes a fixed set of phrases and shows the trainer and simulated movement.

## Start a trainer

1. Download the [Windows ZIP](https://github.com/SamiKamara/robot-hub/releases/tag/v1.0.0), extract the whole archive and double-click `RobotHub.exe`.
2. Select **Reachy → Personal Trainer Software** or **Spot → Exercise Trainer Software**.
3. Keep **Simulation** selected. If the screen shows an OpenAI provider, open **Settings / AI provider**, choose **Local fixture**, save the provider and return.
4. Choose **Start local simulation**. Use the action buttons, or type the phrases below and select **Send test text**.

| Trainer | Try this phrase | What to look for |
| --- | --- | --- |
| Reachy | `show the elbow preview` | Both forearms bend and then return to the resting pose. |
| Reachy | `let's take a desk break` | Reachy cues and demonstrates a three-movement sequence. |
| Spot | `walk two rounds` | Spot walks the sequence CENTER–LEFT–CENTER–RIGHT–CENTER twice. Start at CENTER. |
| Spot | `body preview` | At CENTER, Spot lowers and raises its body once. |

Use **Pause** during a routine, then **Resume** or **Skip**. **STOP** ends the session and cancels pending actions. Stop the current session before starting the other trainer. Spot **Manual Control** also has a simulation where you can try operator controls separately from the trainer.

## Try spoken interaction

1. With the chosen trainer and **Simulation** selected, open **Settings / AI provider**. Enter your OpenAI key and choose **Save on this device**.
2. Select **OpenAI live**, choose a model available to your account, and use **Save provider and model**. **Test connection** sends a fixed test message to the selected model.
3. Turn on **Voice**, return and start the simulation. Use a Windows microphone and speaker or headphones. In a ready session, speak an English request such as “Show the elbow preview” or “Walk one round.” A quiet gap ends the recorded turn. The app transcribes the turn through OpenAI and plays the generated reply.
4. Use **Pause**, **Resume** and **STOP** on screen as needed. Speaking during movement pauses it. Resume explicitly when ready. Provider selections are stored for each trainer and backend. Repeat the provider selection when switching to the other trainer.

The app keeps the key in Windows-protected local storage. Use **Remove saved key** in Settings to clear it. [Voice behavior and controls](architecture/AUTOMATIC_VOICE.md)

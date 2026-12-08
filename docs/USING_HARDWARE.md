# Use Robot Hub with physical robots

Use the [Windows release](https://github.com/SamiKamara/robot-hub/releases/tag/v1.0.0) with an on-site operator, a clear work area and the lab's independent physical emergency stop. Prepare an operator profile for the device and room. The release verification covers software and SDK doubles. It records no new physical qualification. [Verification and limitations](status/CURRENT.md)

## Reachy Personal Trainer Software

1. Connect the PC to the robot's network. Open **Reachy → Personal Trainer Software → Hardware**. The Windows ZIP includes the Reachy SDK runtime. For custom runtimes, follow [bridge setup](../bridges/SETUP.md).
2. Enter or verify the device's endpoint and use **Connect / Read state** to check identity and fresh joint data. End the diagnostic session before starting the trainer. The application tries verified direct Ethernet first when available, then the saved endpoint.
3. Use the built-in profile for the matching Reachy 2023 configuration. For another supported configuration, use **Prepare / repair saved trainer profile** and record measured calibration and motion bounds. Keep the arms and their workspace clear before starting.
4. Choose **Start hardware trainer**. The prepared profile can stiffen and move the arms to Neutral Arms during startup. Wait for the ready state before trying a supported exercise, such as a shoulder mobility demonstration.
5. Press **STOP / End trainer** and verify measured hold and release of the connection. For optional robot audio, select **Use Reachy's microphone and speaker** before starting. Windows audio is the default.

[Reachy startup and profile](testing/REACHY_ONE_CLICK_2026-11-13.md) · [Reachy diagnostic procedure](testing/H1_REACHY_OPERATOR.md)

## Spot Exercise Trainer Software

1. Install the pinned Spot SDK into a Windows x64 CPython 3.12 environment. In PowerShell, from the extracted player folder, run:

   ```powershell
   py -3.12 -m venv "$env:LOCALAPPDATA\RobotHub\Runtimes\spot"
   & "$env:LOCALAPPDATA\RobotHub\Runtimes\spot\Scripts\python.exe" -m pip install -r .\HardwareBridges\requirements-spot.txt
   ```

   From a source checkout, the requirements file is `bridges/requirements-spot.txt`.
2. Connect the PC to Spot's network. Open **Spot → Exercise Trainer Software → Hardware**. Supply the venv's `Scripts\python.exe`, Spot's SDK endpoint and its operator credentials in the app. Use **Connect / Read state** to verify the identity and fresh state, then end the diagnostic session.
3. In **Prepare / repair saved trainer profile**, review the operator configuration for the robot, emergency stop, starting pose, clear operating area and allowed actions. Place Spot at the intended CENTER, facing the starting direction. The selected fixed-40-cm profile records CENTER and places the two walking stations 40 cm to each side along the initial axis.
4. Choose **Start hardware trainer**. The prepared session takes control, powers on and stands, then verifies CENTER and readiness. Start with an approved action. If a walking round is refused away from CENTER, use **Return to CENTER** when offered and wait for measured arrival before issuing a new request.
5. Press **STOP / End trainer** and verify safe power-off and lease release before closing or switching apps.

[Spot SDK and setup](../bridges/SPOT.md) · [Spot diagnostic procedure](testing/H1_SPOT_OPERATOR.md) · [Trainer action qualification](testing/H2_TRAINER_OPERATOR.md)

## Voice, stop and Manual Control

Select and save **OpenAI live** for the **Hardware** backend when using spoken interaction. The OpenAI key and basic setup are the same as in the [simulation voice instructions](USING_SIMULATION.md#try-spoken-interaction). For offline hardware operation, use **Local fixture** and typed commands or action buttons.

If STOP or release remains unverified, keep the cleanup screen open and follow the lab's stop procedure. Use the independent emergency stop when required. For the separate Spot operator utility, follow [Manual Control operation](../modules/robots/spot/apps/manual-control/PLAN.md).

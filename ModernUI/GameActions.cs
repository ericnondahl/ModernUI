using Brutal.GlfwApi;
using KSA;

namespace ModernUI;

/// <summary>
/// What the HUD's controls do, through the same paths as the game's own buttons and keys,
/// so they keep the game's checks (control lockouts, alerts, sounds) and its timing.
/// </summary>
public static class GameActions
{
	// Commands to a vehicle are added to the game's buffers inside CommandDelay.From(vehicle),
	// as the stock buttons, keys and windows add them (KSA 2026.12.16): with the Signal Delay
	// rule on they arrive after the light time, and without signal (and no crew able to fly)
	// they are refused with the game's alert.

	// ---- flight computer settings: autopilot, engines, RCS, burns, frames ------------
	// As GaugeButtonFlightComputer does: queued, then Vehicle.SetEnum or ToggleEnum.

	public static void Apply(Vehicle v, Enum value, bool toggle = false)
	{
		using (CommandDelay.From(v))
			InputEvents.FlightComputerInputBuffer.Add(new InputEvents.FlightComputerInputData
			{
				Vehicle = v,
				Toggle = toggle,
				EnumValue = value,
			});
	}

	/// <summary>Whether the stock button for this setting would be lit.</summary>
	public static bool IsOn(Vehicle v, Enum value) => v.IsSet(value, false);

	/// <summary>Whether the stock button for this setting would be greyed out.</summary>
	public static bool IsDisabled(Vehicle v, Enum value) => v.IsFlightComputerDisabled(value);

	// ---- staging: the stock key (Space, on release) ------------------------------------

	/// <summary>
	/// Stages as the stock key does. The game checks the key's lockout (no control, and since
	/// KSA 2026.12.7 no signal) when the key is pressed, before it queues the stage, so it is
	/// checked here too, with the game's alert.
	/// </summary>
	public static void ActivateNextStage(Vehicle v)
	{
		using (CommandDelay.From(v))
		{
			var lockout = Vehicle.ControlsLockout.Create(Universe.GetSimulationSpeed(), v.FlightComputer.AttitudeMode,
				v.FlightComputer.BurnMode, v.Authority, v.Id);
			if (lockout.AlertIfNoFullControl("staging"))
				return;
			InputEvents.VehicleInputBuffer.Add(new InputEvents.VehicleInputData
			{
				Vehicle = v,
				Action = InputAction.CameraUp,
				KeyAction = GlfwKeyAction.Release,
			});
		}
	}

	// ---- target: as the map's and the planners' target buttons -------------------------

	public static void ClearTarget(Vehicle v)
	{
		using (CommandDelay.From(v))
			InputEvents.ChangeTargetBuffer.Add(new InputEvents.ChangeTargetData { Vehicle = v, Target = null });
	}

	// ---- staging: as the stock Sequence panel's drags and switches ---------------------

	public static void ChangeSequence(Vehicle v, InputEvents.SequenceChangeData change)
	{
		using (CommandDelay.From(v))
			InputEvents.SequenceChangeBuffer.Add(change);
	}

	/// <summary>The next stage's number, or -1 when every stage has fired.</summary>
	public static int NextStage(Vehicle v) => v.Parts.SequenceList.GetNextSequenceNumber();

	// ---- time warp: the stock keys and menu ----------------------------------------------

	public static void WarpFaster() => Warp(InputAction.SimSpeedIncrease);
	public static void WarpSlower() => Warp(InputAction.SimSpeedDecrease);
	public static void WarpRealtime() => Warp(InputAction.SimSpeedDefault);

	static void Warp(InputAction action) =>
		InputEvents.SimSpeedBuffer.Add(new InputEvents.SimSpeedData { Action = action });

	/// <summary>
	/// Warps to a moment, or stops if already warping there, as the stock warp-to buttons
	/// (GaugeButtonWarpTo) do.
	/// </summary>
	public static void ToggleWarpTo(UniverseTime t) =>
		InputEvents.AutoWarpBuffer.Add(new InputEvents.AutoWarpData { StopWarp = IsWarpingTo(t), WarpToTime = t });

	/// <summary>
	/// Whether the auto-warp is heading for this moment. Event times (the next apoapsis, say)
	/// are worked out again each frame and drift a little, so "the same moment" is within a
	/// minute, or 1% of the time left, of where the warp is heading.
	/// </summary>
	public static bool IsWarpingTo(UniverseTime t)
	{
		if (!Universe.IsAutoWarpActive || Universe.AutoWarpTime is not { } target)
			return false;
		double now = Universe.GetElapsedSeconds();
		double tolerance = Math.Max(60, 0.01 * Math.Abs(t.Seconds() - now));
		return Math.Abs(target.Seconds() - t.Seconds()) < tolerance;
	}

	/// <summary>
	/// Whether a warp-to button for this moment is usable, as GaugeButtonWarpTo decides: not
	/// landed, and the moment exists.
	/// </summary>
	public static bool CanWarpTo(Vehicle v, UniverseTime t) =>
		v.Situation != Situation.Landed && !double.IsInfinity(t.Seconds()) && t < UniverseTime.EndOfTime && t.Seconds() > 60.0;
}

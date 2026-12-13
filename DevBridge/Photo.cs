using KSA;
using HarmonyLib;

namespace DevBridge;

/// <summary>
/// For screenshots of the HUD: the game's menu bar off (a prefix on Program.DrawMenuBar) and
/// place names off,
/// and the orbit camera and the sim's speed set without the console commands, whose log
/// lines show on screen.
/// </summary>
public static class Photo
{
	public static volatile bool HideMenuBar;

	internal static void Patch(Harmony harmony)
	{
		var method = AccessTools.Method(typeof(Program), "DrawMenuBar");
		if (method == null)
			Console.WriteLine("DevBridge: Program.DrawMenuBar not found; /photo can't hide the menu bar");
		else
			harmony.Patch(method, prefix: new HarmonyMethod(typeof(Photo), nameof(SkipWhileHidden)));
	}

	static bool SkipWhileHidden() => !HideMenuBar;

	// labels: the names of places on the ground (the game's Location Names setting, for
	// this run only; not saved).
	public static object? Set(string? menuBar, string? labels)
	{
		if (menuBar != null)
			HideMenuBar = menuBar == "0";
		if (labels != null)
			GameSettings.Current.Interface.LocationNames = labels != "0";
		return new { menuBar = !HideMenuBar, labels = GameSettings.Current.Interface.LocationNames };
	}

	// The simulation's speed (0 pauses it), as the console's simspeed sets it, without its
	// log line on screen.
	public static object? SimSpeed(double speed)
	{
		InputEvents.SimSpeedBuffer.Add(new InputEvents.SimSpeedData { Speed = new KSA.SimSpeed(speed) });
		return new { speed };
	}

	// The flight camera around the vehicle: azimuth and elevation in radians, distance as
	// the game's distancePower (log10 of metres, roughly); fov in degrees (the game's default
	// is 50; this run only). Missing values stay as they are.
	public static object? OrbitCamera(double? azimuth, double? elevation, double? distancePower, double? fov)
	{
		var camera = Program.MainViewport.BaseCamera;
		if (fov is { } f)
			camera.SetFieldOfView((float)f);
		var view = Program.MainViewport.OrbitController.View
			?? throw new InvalidOperationException("no orbit camera (in map view?)");
		if (azimuth is { } a) view.Azimuth = a;
		if (elevation is { } e) view.Elevation = e;
		if (distancePower is { } d) view.DistancePower = d;
		return new { azimuth = view.Azimuth, elevation = view.Elevation, distancePower = view.DistancePower,
			fov = Math.Round(camera.GetFieldOfView() * 180 / Math.PI, 1) };
	}

	// The HUD's colour (ModernUI's Settings.Current.Color, by reflection, as the bridge reads
	// its buttons), for this run only: the Mods menu's choice, without saving it.
	public static object? HudColor(string? color)
	{
		var type = AppDomain.CurrentDomain.GetAssemblies()
			.Select(a => a.GetType("ModernUI.Settings")).FirstOrDefault(t => t != null)
			?? throw new InvalidOperationException("ModernUI isn't loaded");
		var settings = type.GetProperty("Current", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null)
			?? throw new MissingMemberException("ModernUI.Settings.Current");
		var property = type.GetProperty("Color") ?? throw new MissingMemberException("ModernUI.Settings.Color");
		if (color != null)
			property.SetValue(settings, Enum.Parse(property.PropertyType, color, ignoreCase: true));
		return new { color = property.GetValue(settings)?.ToString() };
	}
}

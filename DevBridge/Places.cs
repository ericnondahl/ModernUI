using Brutal.Numerics;
using KSA;

namespace DevBridge;

/// <summary>
/// Somewhere other than Earth, for screenshots: the controlled vehicle on another body's
/// surface or in orbit around it, placed by where the sun is.
/// </summary>
public static class Places
{
	static Celestial Body(string id)
		=> Universe.CurrentSystem?.Get(id) as Celestial ?? throw new ArgumentException($"no body '{id}'; see the console's celestials");

	static Astronomical Astro(string id)
		=> Universe.CurrentSystem?.Get(id) as Astronomical ?? throw new ArgumentException($"no body '{id}'; see the console's celestials");

	static Vehicle Controlled()
		=> Program.ControlledVehicle ?? throw new InvalidOperationException("no controlled vehicle");

	// The direction from a body to another, in the body's fixed (rotating) frame.
	static double3 DirCcf(Celestial body, Astronomical other, UniverseTime time)
	{
		var cce = double3.Normalize(other.GetPositionEcl() - body.GetPositionEcl());
		var ccf2Cce = doubleQuat.Concatenate(body.GetCcf2Cci(time), body.GetCci2Cce());
		return cce.Transform(doubleQuat.Inverse(ccf2Cce));
	}

	static double Elevation(Celestial body, double lat, double lon, double3 dirCcf)
		=> Math.Asin(Math.Clamp(double3.Dot(body.GetDirCcfFromLatLon(lat, lon), dirCcf), -1, 1)) * 180 / Math.PI;

	// /land: the controlled vehicle on a body's surface, through the game's own teleport.
	public static object? Land(string bodyId, double lat, double lon)
	{
		var body = Body(bodyId);
		Controlled().TeleportToLocation(body, lat, lon);
		return new { body = body.Id, lat, lon };
	}

	// /spot: the longitudes at a latitude where the sun stands sunel degrees high (one where
	// it rises, one where it sets), with how high another body (look, e.g. Earth from Luna)
	// stands there.
	public static object? Spot(string bodyId, double lat, double sunEl, string? look)
	{
		var body = Body(bodyId);
		var time = Universe.GetNextSimStep().NextTime;
		var sun = DirCcf(body, Astro("Sol"), time);
		var other = look != null ? DirCcf(body, Astro(look), time) : (double3?)null;
		var spots = new List<object>();
		double prev = Elevation(body, lat, -180, sun);
		for (double lon = -179.5; lon <= 180; lon += 0.5)
		{
			double el = Elevation(body, lat, lon, sun);
			if ((prev - sunEl) * (el - sunEl) <= 0 && prev != el)
				spots.Add(new
				{
					lon,
					sunEl = Math.Round(el, 2),
					sun = el > prev ? "rising" : "setting",
					lookEl = other is { } o ? Math.Round(Elevation(body, lat, lon, o), 2) : (double?)null,
				});
			prev = el;
		}
		return new { body = body.Id, lat, spots };
	}

	// /orbit: the controlled vehicle on a circular orbit alt metres above a body, going
	// east. phase: degrees round from the point under the sun (0: noon, 180: midnight; the
	// terminator near 90 or 270); lat: degrees from the equator, which is the orbit's
	// inclination (rings lie in the equator).
	public static object? Orbit(string bodyId, double altitude, double lat, double phase)
	{
		var body = Body(bodyId);
		var v = Controlled();
		var time = Universe.GetNextSimStep().NextTime;
		var parent = (IParentBody)body;
		var axis = double3.Normalize(parent.GetAngularVelocityCci());
		var sunCci = double3.Normalize(Astro("Sol").GetPositionEcl() - body.GetPositionEcl()).Transform(doubleQuat.Inverse(body.GetCci2Cce()));
		var s = double3.Normalize(sunCci - axis * double3.Dot(sunCci, axis));
		double p = phase * Math.PI / 180, l = lat * Math.PI / 180;
		var eq = s * Math.Cos(p) + double3.Cross(axis, s) * Math.Sin(p);
		var up = double3.Normalize(eq * Math.Cos(l) + axis * Math.Sin(l));
		var positionCci = up * (body.MeanRadius + altitude);
		var velocityCci = double3.Normalize(double3.Cross(axis, up)) * Math.Sqrt(parent.Mu / positionCci.Length());
		var orbit = KSA.Orbit.CreateFromStateCci(body, time, positionCci, velocityCci, new Random(1).RandomColor());
		InputEvents.TeleportInputBuffer.Add(new InputEvents.TeleportInputData { Vehicle = v, Orbit = orbit });
		Program.MainViewport.MapCamera.SetFollow(v, tidalLocking: false, changeControl: false, alert: false);
		return new { vehicle = v.Id, body = body.Id, altitude, lat, phase };
	}
}

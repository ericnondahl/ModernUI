using Brutal.Numerics;
using KSA;

namespace ModernUI;

/// <summary>
/// One propellant, summed over every tank on the vehicle. Colour: the game's colour for the
/// substance (its tank bars'), if it has one. Rate: kilograms per second of game time,
/// negative while it drains; NaN until measured (see Rates).
/// </summary>
public readonly record struct Propellant(string Name, float Mass, float Fraction, float4? Colour, double Rate);

/// <summary>
/// The vehicle's batteries, summed as the stock Resources panel's Electricity row. Rate:
/// watts in (positive) or out (negative) of them; NaN until measured.
/// </summary>
public readonly record struct Power(double Fraction, double Rate);

/// <summary>
/// The numbers the HUD shows, read once per frame. Keeping game-API calls in this one
/// file means a KSA update that renames something breaks one place, not every gauge.
/// </summary>
public readonly record struct Telemetry(
	string VehicleId,
	double SurfaceSpeed,
	/// <summary>
	/// Altitude as the stock gauge shows it (Vehicle.NavBallData.Altitude): above the ground
	/// or sea, whichever is higher, in the surface frame; above the body's mean radius in every
	/// other frame.
	/// </summary>
	double Altitude,
	/// <summary>Whether Altitude is above the ground (the surface frame) rather than the mean radius.</summary>
	bool AltitudeAboveGround,
	/// <summary>Circular orbital speed at the vehicle's distance from its body's centre.</summary>
	double OrbitalSpeedHere,
	/// <summary>Height of the body's atmosphere above its mean radius; 0 without one.</summary>
	double AtmosphereHeight,
	double MissionSeconds,
	bool BeforeLiftoff,
	float Throttle,
	bool EnginesOn,
	IReadOnlyList<Propellant> Propellants,
	/// <summary>Null on a vehicle without batteries.</summary>
	Power? Power,
	NavballState Navball,
	/// <summary>Delta-v left and thrust-to-weight, as the stock engine gauge shows them.</summary>
	double DeltaV,
	/// <summary>Delta-v of every stage left, as the stock staging panel's total.</summary>
	double TotalDeltaV,
	double ThrustToWeight,
	/// <summary>Apoapsis and periapsis heights above the surface; null where the stock gauge blanks them.</summary>
	double? Apoapsis,
	double? Periapsis,
	UniverseTime NextApoapsis,
	UniverseTime NextPeriapsis,
	UniverseTime Now,
	double SimSpeed,
	bool AutoWarp,
	int NextStage)
{
	public static Telemetry Read(Vehicle vehicle)
	{
		// Speeds, as wide-frog/KSA-ReGUI's FlightData.cs computes them.
		double3 positionCci = vehicle.Orbit.StateVectors.PositionCci;
		double3 orbitalVelocity = vehicle.Orbit.StateVectors.VelocityCci;
		// Surface speed = orbital velocity minus the planet's rotation under the vehicle.
		double3 rotation = double3.Cross(vehicle.Orbit.Parent.GetAngularVelocityCci(), positionCci);
		double3 surfaceVelocity = orbitalVelocity - rotation;

		double radius = positionCci.Length();
		double circular = Math.Sqrt(vehicle.Orbit.Parent.Mu / Math.Max(radius, 1));
		double meanRadius = vehicle.Orbit.Parent is Celestial body ? body.MeanRadius : radius;
		double atmosphere = Math.Max(vehicle.PhysicsEnvironment.AtmosphereRadius.Value() - meanRadius, 0);

		var (missionSeconds, beforeLiftoff) = MissionClock.Update(vehicle);
		Rates.BeginFrame(vehicle.Id);

		return new Telemetry(
			VehicleId: vehicle.Id,
			SurfaceSpeed: surfaceVelocity.Length(),
			Altitude: vehicle.NavBallData.Altitude,
			AltitudeAboveGround: vehicle.NavBallData.Frame == VehicleReferenceFrame.EnuBody,
			OrbitalSpeedHere: circular,
			AtmosphereHeight: atmosphere,
			MissionSeconds: missionSeconds,
			BeforeLiftoff: beforeLiftoff,
			Throttle: vehicle.GetManualThrottle(),
			EnginesOn: vehicle.IsAnyEngineActive(),
			Propellants: ReadPropellants(vehicle.Parts),
			Power: ReadPower(vehicle.Parts),
			Navball: NavballState.Read(vehicle),
			DeltaV: vehicle.NavBallData.DeltaV,
			TotalDeltaV: vehicle.Parts.PerformanceSequences.TotalDeltaV,
			ThrustToWeight: vehicle.NavBallData.ThrustWeightRatio,
			Apoapsis: ReadApoapsis(vehicle),
			Periapsis: ReadPeriapsis(vehicle),
			NextApoapsis: vehicle.NextApoapsisTime,
			NextPeriapsis: vehicle.NextPeriapsisTime,
			Now: Universe.GetElapsedTime(),
			SimSpeed: Universe.GetSimulationSpeed(),
			AutoWarp: Universe.IsAutoWarpActive,
			NextStage: GameActions.NextStage(vehicle));
	}

	// As Program's gauge update blanks them: apoapsis at or below 1 m, periapsis at or below
	// 1 m or on a trajectory that ends in an impact.
	static double? ReadApoapsis(Vehicle v) => v.Orbit.ApoapsisAltitude is var a && a > 1 ? a : null;

	static double? ReadPeriapsis(Vehicle v)
	{
		double p = v.Orbit.PeriapsisAltitude;
		bool impact = v.FlightPlan.FirstPatch?.EndTransition == PatchTransition.Impact;
		return p > 1 && !impact ? p : null;
	}

	// As the game's Resources panel gathers its rows (ResourcesPanel.Gather): every
	// substance in the vehicle's tanks, its stored and container volumes summed, without
	// the life-support tanks and the habitats' food and scrubber canisters.
	static readonly HashSet<Mole> LifeSupport = [];
	static readonly Dictionary<SubstancePhase, (float Mass, float Stored, float Capacity)> Sums = [];

	static List<Propellant> ReadPropellants(PartTree parts)
	{
		LifeSupport.Clear();
		Sums.Clear();
		foreach (Tank tank in parts.Tanks.Modules)
			if (tank.RoleAffinity.IsLifeSupportOnly())
				foreach (Mole mole in tank.Moles)
					LifeSupport.Add(mole);
		foreach (Habitat habitat in parts.Modules.Get<Habitat>())
		{
			LifeSupport.Add(habitat.Food);
			LifeSupport.Add(habitat.Canisters);
		}

		var moles = parts.Moles.ModulesAndStates.GetEnumerator();
		while (moles.MoveNext())
		{
			var entry = moles.Current;
			if (LifeSupport.Contains(entry.Module))
				continue;
			var phase = entry.Module.SubstancePhase;
			float mass = entry.State.Mass;
			Sums.TryGetValue(phase, out var sum);
			Sums[phase] = (sum.Mass + mass, sum.Stored + entry.Module.GetStoredVolume(mass), sum.Capacity + entry.Module.ContainerVolume);
		}

		var result = new List<Propellant>(Sums.Count);
		foreach (var (phase, sum) in Sums)
			if (sum.Capacity > 0)
				result.Add(new Propellant(phase.Substance.ShortName.ToUpperInvariant(), sum.Mass,
					Math.Clamp(sum.Stored / sum.Capacity, 0, 1), phase.Substance.UiColor,
					Rates.Measure(phase, sum.Mass, sum.Capacity)));
		// The biggest tanks first: the main propellants before RCS and the like.
		result.Sort((a, b) => b.Mass.CompareTo(a.Mass));
		return result;
	}

	/// <summary>Battery charge and capacity, in joules, summed over the vehicle as ResourcesPanel.Gather sums them.</summary>
	public static (double Charge, double Capacity, bool Any) ReadBatteries(PartTree parts)
	{
		double charge = 0, capacity = 0;
		bool any = false;
		var batteries = parts.Batteries.ModulesAndStates.GetEnumerator();
		while (batteries.MoveNext())
		{
			any = true;
			charge += batteries.Current.State.Charge.Value();
			capacity += batteries.Current.Module.MaximumCapacity.Value();
		}
		return (charge, capacity, any);
	}

	static readonly object Electricity = new();

	static Power? ReadPower(PartTree parts)
	{
		var (charge, capacity, any) = ReadBatteries(parts);
		if (!any || capacity <= 0)
			return null;
		return new Power(Math.Clamp(charge / capacity, 0, 1), Rates.Measure(Electricity, charge, capacity));
	}
}

/// <summary>
/// How fast each stored amount (a propellant's mass, the batteries' charge) is changing, per
/// second of game time: the change across the last second or so of real time, so it reads
/// steadily at 1x and at any warp, and holds its last value while paused. A change in what
/// holds it (a stage dropped, a vessel docked: its capacity changed) starts that one over
/// rather than reading as a flow, as does another vehicle or the clock going back.
/// </summary>
static class Rates
{
	const double Window = 1.0;      // seconds of real time measured across
	const double MinSpan = 0.25;    // real seconds of samples before the first reading

	sealed class Track
	{
		public readonly Queue<(double Real, double Game, double Amount)> Samples = new();
		public double Capacity;
		public double Rate = double.NaN;
	}

	static readonly Dictionary<object, Track> Tracks = [];
	static string? _vehicle;
	static double _game = double.NegativeInfinity;
	static double _real;

	public static void BeginFrame(string vehicle)
	{
		double game = Universe.GetElapsedSeconds();
		if (vehicle != _vehicle || game < _game)
		{
			Tracks.Clear();
			_vehicle = vehicle;
		}
		_game = game;
		_real = Environment.TickCount64 / 1000.0;
	}

	/// <summary>The amount's rate of change per game second; NaN until there is enough to tell.</summary>
	public static double Measure(object key, double amount, double capacity)
	{
		if (!Tracks.TryGetValue(key, out var track))
			Tracks[key] = track = new Track();
		if (track.Capacity != capacity)
		{
			track.Samples.Clear();
			track.Capacity = capacity;
			track.Rate = double.NaN;
		}
		var samples = track.Samples;
		samples.Enqueue((_real, _game, amount));
		// Keep one sample at least a window old, to measure from.
		while (samples.Count > 2 && _real - samples.ElementAt(1).Real >= Window)
			samples.Dequeue();
		var (real, game, from) = samples.Peek();
		double span = _game - game;
		if (_real - real >= MinSpan && span > 0)
			track.Rate = (amount - from) / span;
		return track.Rate;
	}
}

/// <summary>
/// T+ for the controlled vehicle: from the moment it last left the ground (its situation
/// lost all contact). A vehicle that hasn't touched the ground since we started watching
/// it counts from when it was made (Vehicle.LaunchGameTime), as the game's own clock does.
/// </summary>
static class MissionClock
{
	static string? _vehicle;
	static double _lastNow = double.NegativeInfinity;
	static bool _grounded;
	static double? _liftoff;

	public static (double Seconds, bool BeforeLiftoff) Update(Vehicle vehicle)
	{
		double now = Universe.GetElapsedSeconds();
		bool grounded = vehicle.Situation.HasAnyContact();
		// Another vehicle, or the clock went back (a new game, a loaded save): start over.
		if (vehicle.Id != _vehicle || now < _lastNow)
		{
			_vehicle = vehicle.Id;
			_liftoff = null;
			_grounded = grounded;
		}
		_lastNow = now;
		if (grounded)
			_liftoff = null;
		else if (_grounded)
			_liftoff = now;
		_grounded = grounded;

		if (grounded)
			return (0, true);
		return (now - (_liftoff ?? vehicle.LaunchGameTime.Seconds()), false);
	}
}

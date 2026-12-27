using Brutal.ImGuiApi;
using Brutal.Numerics;
using Core;
using KSA;

namespace ModernUI;

/// <summary>
/// The vehicle's signal home, as the stock attitude gauge's COMMS light shows it (KSA
/// 2026.12.16): right of the navball, under the roll, a dot and a word. Green LINK: a signal
/// straight to a ground station, or to a crewed vehicle in control (a control point). Yellow
/// LOSING: the signal is lost within 5 minutes. Yellow RELAY: a signal only through other
/// vehicles. Yellow NO SIGNAL: lost, but the crew can still fly. Red NO SIGNAL: lost, and
/// losing it has cost control. With Signal colours off, the dot is in the HUD's colour:
/// filled with a signal, a ring without one. Hovered, it gives the game's own details: the
/// station or relay, or why the signal was lost, what control is left, the command delay, and
/// when the signal next changes. It shows only while the save's Require Signal rule is on, as
/// the stock light does.
/// </summary>
public static class Comms
{
	const float SmallSize = 17;
	static ImColor8 White => Theme.Ink(255);
	static ImColor8 Dim => Theme.Ink(166);
	static ImColor8 Faint => Theme.Ink(102);

	// The stock light's colours (GaugeButtonComms): the game's indexed green, yellow and red.
	static readonly ImColor8 Green = new(90, 220, 110, 255);
	static readonly ImColor8 Yellow = new(240, 210, 60, 255);
	static readonly ImColor8 Red = new(255, 80, 70, 255);
	static readonly ImColor8 CaptionFill = new(0, 0, 0, 210);

	/// <summary>
	/// What the light shows, as the stock light decides it; null while the rule is off. Since
	/// KSA 2026.12.16 it warns 5 minutes before the signal is lost, from the game's forecast
	/// for the controlled vehicle.
	/// </summary>
	public static CommsLight? Light(Vehicle v) =>
		Universe.Rules.RequireSignal
			? CommsStatusText.LightOf(in v.Signal, v.Authority,
				v == Program.ControlledVehicle ? CommsForecast.SecondsToLoss(Universe.GetElapsedTime()) : double.PositiveInfinity)
			: null;

	/// <summary>Whether the vehicle has full control: the stock STAGE, IGNITE and SHUTDOWN need it.</summary>
	public static bool FullControl(Vehicle v) => v.Authority == ControlAuthority.Full;

	static string? _caption;
	static float2 _captionAt;

	/// <summary>
	/// The readout, its top left at `at` (design units): COMMS over the dot and word, as the
	/// navball's frame speed on the other side. A hit area over it shows the details.
	/// </summary>
	public static void Draw(Canvas c, float2 at, Vehicle v)
	{
		_caption = null;
		if (Light(v) is not { } light)
			return;
		var (word, colour) = light switch
		{
			CommsLight.Connected => ("LINK", Green),
			CommsLight.AboutToLose => ("LOSING", Yellow),
			CommsLight.RelayOnly => ("RELAY", Yellow),
			CommsLight.LostStillControlled => ("NO SIGNAL", Yellow),
			CommsLight.Lost => ("NO SIGNAL", Red),
			_ => ("—", Faint),
		};
		c.Text(Fonts.Medium, SmallSize - 3, at, Align.Left, Dim, "COMMS", tracking: 1.4f);
		const float dot = 4.5f;
		var valueY = at.Y + 20;
		if (light != CommsLight.Unlit)
		{
			var centre = new float2(at.X + dot, valueY);
			if (Settings.Current.SignalColors)
				c.FillCircle(centre, dot, colour);
			else if (light is CommsLight.Connected or CommsLight.AboutToLose or CommsLight.RelayOnly)
				c.FillCircle(centre, dot, White);
			else
				c.Circle(centre, dot - 0.75f, White, 1.5f);
		}
		float textX = at.X + (light != CommsLight.Unlit ? 2 * dot + 6 : 0);
		c.Text(Fonts.SemiBold, SmallSize, new float2(textX, valueY), Align.Left, light == CommsLight.Unlit ? Faint : White, word, tracking: 1);

		// The hit area, in a region of its own so hovering it takes no clicks from the game
		// elsewhere; the caption is drawn later, over everything (DrawOverlay).
		float width = textX - at.X + c.MeasureText(Fonts.SemiBold, SmallSize, word, tracking: 1);
		var min = at - new float2(0, 10);
		var max = new float2(at.X + Math.Max(width, c.MeasureText(Fonts.Medium, SmallSize - 3, "COMMS", tracking: 1.4f)), valueY + 10);
		Controls.BeginRegion(c, "comms", min, max);
		Controls.Area(c, "COMMS", min, max, out bool hovered, out _);
		Controls.EndRegion();
		if (hovered)
		{
			_caption = Details(v);
			_captionAt = new float2(min.X, min.Y - 4);
		}
	}

	/// <summary>The hovered readout's details, over everything else.</summary>
	public static void DrawOverlay(Canvas c)
	{
		if (_caption is not { } caption)
			return;
		const float size = SmallSize - 3, lineHeight = 22;
		var lines = caption.Split('\n');
		float w = lines.Max(l => c.MeasureText(Fonts.Medium, size, l, tracking: 1.2f)) + 16;
		// Above the readout, clear of the buttons under it; kept on screen, as a long reason
		// can be wide.
		float h = lines.Length * lineHeight;
		var min = new float2(Math.Min(_captionAt.X, c.Size.X - w - 8), _captionAt.Y - h);
		c.FillRect(min, min + new float2(w, h), CaptionFill, 4);
		for (int i = 0; i < lines.Length; i++)
			c.Text(Fonts.Medium, size, min + new float2(8, lineHeight / 2 + i * lineHeight), Align.Left, White, lines[i], tracking: 1.2f);
	}

	/// <summary>
	/// "SIGNAL: CONNECTED TO LC-39A" and "CONTROL: FULL", in the game's words (its COMMS light's
	/// tooltip, GaugeButtonComms.OnHovered): with Signal Delay on, the delay and the commands on
	/// their way; and when the signal is next lost or back.
	/// </summary>
	static string Details(Vehicle v)
	{
		Span<char> buffer = stackalloc char[384];
		var text = new SpanBuilder(buffer);
		text.Append("Signal: ");
		CommsStatusText.AppendStatus(CommsNetwork.Explain(v), ref text);
		text.Append("\nControl: ");
		text.Append(CommsStatusText.ControlName(v.Authority));
		var now = Universe.GetElapsedTime();
		if (Universe.Rules.RequireSignal && Universe.Rules.Comms.SignalDelay)
		{
			text.Append("\nDelay: ");
			CommsStatusText.AppendCommandDelay(CommandDelay.DelayOf(v, Universe.Rules), ref text);
			text.Append("\nCommands on the way: ");
			CommsStatusText.AppendOnTheWay(CommandDelay.OnTheWay(v, now), now, ref text);
		}
		// The forecast is the controlled vehicle's.
		if (v == Program.ControlledVehicle)
			CommsStatusText.AppendNextChange(ref text, now);
		return new string(text.Written).ToUpperInvariant();
	}
}

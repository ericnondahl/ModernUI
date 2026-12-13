using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using KSA;

namespace ModernUI;

/// <summary>
/// The part window in flight (click a part, then Open Details), in the HUD's style: a dark
/// panel with no title strip, the part's name in tracked capitals, the HUD's colour and Barlow
/// inside, outlined buttons. The menu a click on a part opens gets the same panel and
/// widgets. Only the look changes. The game still draws the window and
/// everything in it (actions, tanks, engines, transfers), so whatever a game update adds to
/// it shows up, drawn the game's way.
///
/// The window is a ConsoleStyle window, the style all the game's windows share. While a part
/// draws its window, ConsoleStyle's colours are ours and its widget style gets our colours and
/// font on top; when the part is done, the game's come back. Seven patches: Part.OnDrawUi
/// (which part, and putting the colours back), ConsoleStyle.BeginWindowCore (the frame and
/// title), PushWidgetStyle and PopWidgetStyle (colours and font inside),
/// ImGuiHelper.ColoredFillBar (a tank's contents as the HUD's propellant bars),
/// ImGuiHelper.Draw2ColumnTextWidget (label and value rows in the HUD's colours),
/// ImGuiHelper.DrawCheckbox (a tick box on its label's line), and a transpiler on
/// Part.OnDrawUi for the menu's title (capitals, the HUD's colour). A patch that can't apply,
/// or fails, leaves its part of the window as the game draws it.
/// </summary>
static class PartWindowStyle
{
	/// <summary>A part is about to draw its window; the next ConsoleStyle window is it.</summary>
	static bool _armed;
	/// <summary>Between the part window's begin and the end of the part's drawing.</summary>
	public static bool Inside { get; private set; }
	static string _title = "";
	/// <summary>Colours (and a font) pushed on top of each PushWidgetStyle inside, to pop with it.</summary>
	static readonly Stack<int> Pushed = new();

	/// <summary>Whether to restyle: the player wants it, and ModernUI is on and working (in flight: see BeforePart).</summary>
	static bool Wanted => Settings.Current.StylePartWindows && Settings.Current.Enabled && Failsafe.Tripped == null;

	// ---- Part.OnDrawUi -----------------------------------------------------------------

	/// <summary>
	/// Before a part draws its UI: arm if it draws its window this frame, or style its menu if
	/// that is open (or opens this frame: the part was just clicked).
	/// </summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	public static void BeforePart(Part part)
	{
		_armed = false;
		if (!Wanted || Program.EditorFlag)
			return;
		if (part.IsPartWindowOpen)
		{
			_armed = true;
			_title = part.DisplayName.ToUpperInvariant();
		}
		else if (part.PartClicked || ImGui.IsPopupOpen(MenuId(part)))
			BeginMenu();
	}

	/// <summary>After a part's UI, whatever happened in it: the game's colours come back.</summary>
	public static void AfterPart()
	{
		_armed = false;
		Inside = false;
		Pushed.Clear();
		if (_menuColours > 0)
			ImGui.PopStyleColor(_menuColours);
		if (_menuVars > 0)
			ImGui.PopStyleVar(_menuVars);
		_menuColours = _menuVars = 0;
		Palette.Restore();
	}

	// ---- the menu (a popup the part draws; pushed before it begins, popped after the part) ----

	static int _menuColours, _menuVars;

	/// <summary>The menu's ImGui id: Part.ImGuiContext, private, so read through a delegate.</summary>
	static Func<Part, string>? _menuId;

	static string MenuId(Part part)
	{
		_menuId ??= AccessTools.PropertyGetter(typeof(Part), "ImGuiContext")?.CreateDelegate<Func<Part, string>>()
			?? throw new MissingMemberException(nameof(Part), "ImGuiContext");
		return _menuId(part);
	}

	// Not in a window yet (the popup begins after this), so no Canvas here: an ImGui drawing call
	// outside a window makes ImGui show its "Debug" window. The game's sizes, scaled as its own.
	[MethodImpl(MethodImplOptions.NoInlining)]
	static void BeginMenu()
	{
		foreach (var (col, colour) in MenuColours())
		{
			ImGui.PushStyleColor(col, colour);
			_menuColours++;
		}
		ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, ConsoleStyle.FrameRoundingPx);
		ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, ConsoleStyle.WindowBorderThicknessPx);
		_menuVars = 2;
		Inside = true;
		Palette.Use(Body);
	}

	static IEnumerable<(ImGuiCol, ImColor8)> MenuColours()
	{
		yield return (ImGuiCol.PopupBg, Panel);
		yield return (ImGuiCol.Border, Clear);
	}

	// ---- ConsoleStyle.BeginWindowCore ----------------------------------------------------

	/// <summary>Before the window's frame is drawn: our panel, and no title (we draw it after).</summary>
	public static void BeforeWindow()
	{
		if (!_armed)
			return;
		_armed = false;
		Inside = true;
		Palette.Use(Frame);
	}

	/// <summary>After the frame: our title and close mark, then the colours for inside.</summary>
	public static void AfterWindow(bool open)
	{
		if (!Inside)
			return;
		if (!open)
		{
			AfterPart();
			return;
		}
		DrawTitlebar();
		Palette.Use(Body);
	}

	// ---- ConsoleStyle.PushWidgetStyle / PopWidgetStyle ----------------------------------

	public static void AfterPushWidgetStyle()
	{
		if (!Inside)
			return;
		// The font first: if it throws (a changed font API), nothing is left pushed.
		PushFont();
		int count = 0;
		foreach (var (col, colour) in WidgetColours())
		{
			ImGui.PushStyleColor(col, colour);
			count++;
		}
		Pushed.Push(count);
	}

	public static void BeforePopWidgetStyle()
	{
		if (!Inside || Pushed.Count == 0)
			return;
		ImGui.PopStyleColor(Pushed.Pop());
		ImGui.PopFont();
	}

	// ---- the menu's title (see PartMenuTitle) --------------------------------------------

	static float4 _menuTitleColour;

	/// <summary>The menu title's colour: the HUD's ink while styling, the game's muted grey otherwise.</summary>
	public static ref readonly float4 MenuTitleColour()
	{
		if (!Inside)
			return ref ConsoleStyle.TextMuted;
		var ink = Ink(255);
		var bytes = Unsafe.As<ImColor8, byte4>(ref ink);
		_menuTitleColour = new float4(bytes.X / 255f, bytes.Y / 255f, bytes.Z / 255f, bytes.W / 255f);
		return ref _menuTitleColour;
	}

	/// <summary>The menu's title: the part's name in capitals while styling, as the game has it otherwise.</summary>
	public static string MenuTitle(string name) => Inside ? name.ToUpperInvariant() : name;

	// ---- the look ------------------------------------------------------------------------

	static ImColor8 Ink(byte alpha) => Theme.Ink(alpha);
	static ImColor8 Black(byte alpha) => new(0, 0, 0, alpha);
	static readonly ImColor8 Clear = new(0, 0, 0, 0);

	/// <summary>
	/// The panel: black with no edge, as the HUD's cards (crew, staging, autopilot), but opaque,
	/// as the game's own windows: a window is rows of text over the vessel and the HUD, and
	/// reads best with nothing showing through.
	/// </summary>
	static readonly ImColor8 Panel = Black(255);
	const float FontScale = 1.1f;   // Barlow is smaller on the line than the game's font
	const float TitleTracking = 2f;  // design units, as the HUD's labels

	/// <summary>ConsoleStyle's colours while it draws the window's frame and title bar.</summary>
	static IEnumerable<(string, ImColor8)> Frame()
	{
		yield return ("PanelU32", Panel);
		yield return ("PanelRaisedU32", Clear);      // no title strip: one panel
		yield return ("FrameU32", Clear);            // no edge, as the HUD's cards (also the outside of the link to the part)
		yield return ("HairlineU32", Ink(36));       // under the title
		yield return ("TopHighlightU32", Clear);
		yield return ("BottomShadeU32", Clear);
		// The game's title ("KSA-PRT" and the name) and close mark: drawn by us instead.
		yield return ("TextPrimaryU32", Clear);
		yield return ("TextMutedU32", Clear);
	}

	/// <summary>ConsoleStyle's colours inside the window (rows, rules, the link to the part).</summary>
	static IEnumerable<(string, ImColor8)> Body()
	{
		yield return ("TextPrimaryU32", Ink(255));
		yield return ("TextLabelU32", Ink(200));     // the link to the part while the window has focus
		yield return ("TextMutedU32", Ink(110));
		yield return ("HairlineU32", Ink(70));       // ...and while it hasn't
		yield return ("InsetU32", Black(90));
		yield return ("RowHoverWashU32", Ink(18));
		yield return ("ActiveToolU32", Ink(220));
	}

	/// <summary>ImGui's colours for the widgets inside, as the HUD's controls look.</summary>
	static IEnumerable<(ImGuiCol, ImColor8)> WidgetColours()
	{
		yield return (ImGuiCol.Text, Ink(230));
		yield return (ImGuiCol.TextDisabled, Ink(100));
		yield return (ImGuiCol.TextLink, Ink(255));
		yield return (ImGuiCol.TextSelectedBg, Ink(50));
		yield return (ImGuiCol.Border, Ink(100));            // outlined buttons, as the HUD's
		yield return (ImGuiCol.Button, Black(90));
		yield return (ImGuiCol.ButtonHovered, Ink(40));
		yield return (ImGuiCol.ButtonActive, Ink(70));
		yield return (ImGuiCol.FrameBg, Black(90));
		yield return (ImGuiCol.FrameBgHovered, Ink(30));
		yield return (ImGuiCol.FrameBgActive, Ink(50));
		yield return (ImGuiCol.CheckMark, Ink(255));
		yield return (ImGuiCol.SliderGrab, Ink(200));
		yield return (ImGuiCol.SliderGrabActive, Ink(255));
		yield return (ImGuiCol.Header, Ink(16));             // section headers (a tank, an engine)
		yield return (ImGuiCol.HeaderHovered, Ink(34));
		yield return (ImGuiCol.HeaderActive, Ink(56));
		yield return (ImGuiCol.Separator, Ink(40));
		yield return (ImGuiCol.SeparatorHovered, Ink(100));
		yield return (ImGuiCol.SeparatorActive, Ink(160));
		yield return (ImGuiCol.PlotHistogram, Ink(200));
		yield return (ImGuiCol.PlotHistogramHovered, Ink(255));
		yield return (ImGuiCol.PlotLines, Ink(200));
		yield return (ImGuiCol.PlotLinesHovered, Ink(255));
		yield return (ImGuiCol.TableHeaderBg, Ink(16));
		yield return (ImGuiCol.TableBorderStrong, Ink(60));
		yield return (ImGuiCol.TableBorderLight, Ink(30));
		yield return (ImGuiCol.TableRowBg, Clear);
		yield return (ImGuiCol.TableRowBgAlt, Ink(8));
		yield return (ImGuiCol.ChildBg, Clear);
		yield return (ImGuiCol.PopupBg, Black(230));
		yield return (ImGuiCol.ScrollbarBg, Clear);
		yield return (ImGuiCol.ScrollbarGrab, Ink(60));
		yield return (ImGuiCol.ScrollbarGrabHovered, Ink(100));
		yield return (ImGuiCol.ScrollbarGrabActive, Ink(140));
		yield return (ImGuiCol.ResizeGrip, Ink(40));
		yield return (ImGuiCol.ResizeGripHovered, Ink(100));
		yield return (ImGuiCol.ResizeGripActive, Ink(160));
		yield return (ImGuiCol.NavCursor, Ink(200));
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	static void PushFont() => ImGui.PushFont(Fonts.Get(Fonts.Medium), MathF.Round(ConsoleStyle.InterfaceFontSize * FontScale));

	/// <summary>The part's name in tracked capitals, and a close mark like the HUD's buttons.</summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	static void DrawTitlebar()
	{
		var layout = ConsoleStyle.CurrentLayout;
		float2 min = layout.TitlebarPos, size = layout.TitlebarSize;
		float pad = ConsoleStyle.TitlebarHorizontalPaddingPx, close = ConsoleStyle.CloseButtonSizePx;
		float centreY = min.Y + size.Y / 2;

		var c = Canvas.ForWindow();
		float textSize = c.Units(MathF.Round(ConsoleStyle.InterfaceFontSize * FontScale));
		float closeLeft = min.X + size.X - pad - close;
		string title = c.Fit(Fonts.SemiBold, textSize, _title, c.Units(closeLeft - pad - (min.X + pad)), TitleTracking);
		c.Text(Fonts.SemiBold, textSize, c.Units(new float2(min.X + pad, centreY)), Align.Left, Ink(255), title,
			tracking: TitleTracking, shadow: false);

		// The game's close button is still there (it takes the click); this draws over it.
		var boxMin = new float2(closeLeft, centreY - close / 2);
		var boxMax = boxMin + new float2(close, close);
		bool hovered = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(boxMin, boxMax);
		var draw = ImGui.GetWindowDrawList();
		float line = MathF.Max(1, c.Px(1.2f));
		draw.AddRect(boxMin, boxMax, Ink(hovered ? (byte)210 : (byte)100), c.Px(3), default, line);
		float arm = close * 0.22f;
		var centre = (boxMin + boxMax) / 2;
		var mark = Ink(hovered ? (byte)255 : (byte)200);
		draw.AddLine(centre - new float2(arm, arm), centre + new float2(arm, arm), mark, line);
		draw.AddLine(centre + new float2(-arm, arm), centre + new float2(arm, -arm), mark, line);
	}

	/// <summary>
	/// A fill bar (a tank's oxygen, an engine's propellant) as the HUD's propellant bars: the
	/// name in small tracked capitals, the amount on the right, a thin line under them in the
	/// resource's colour (or the HUD's, see Theme.Resource). Same footprint and hover as the
	/// game's (its tooltip goes by the hover); returns whether it is hovered.
	/// </summary>
	public static bool FillBar(float fraction, float4? fillColor, ReadOnlySpan<char> name, ReadOnlySpan<char> value)
	{
		var c = Canvas.ForWindow();
		float width = ImGui.GetContentRegionAvail().X;
		float height = MathF.Round(ImGui.GetFrameHeight() * 1.25f);
		float2 min = ImGui.GetCursorScreenPos();
		float f = Math.Clamp(fraction, 0f, 1f);

		float fontPx = MathF.Round(ConsoleStyle.InterfaceFontSize * FontScale);
		float line = MathF.Max(1, c.Px(Hud.BarStroke));  // as thick as the HUD's bars
		float barY = min.Y + height - line / 2 - MathF.Round(fontPx * 0.2f);
		float textY = min.Y + (height - line) * 0.42f;
		string label = name.ToString().ToUpperInvariant();
		string amount = value.IsEmpty ? $"{f * 100:0}%" : value.ToString();
		float labelSize = c.Units(fontPx * 0.8f), amountSize = c.Units(fontPx);
		float right = min.X + width;
		float amountWidth = c.MeasureText(Fonts.SemiBold, amountSize, amount, tabular: true);
		label = c.Fit(Fonts.Medium, labelSize, label, c.Units(width) - amountWidth - c.Units(fontPx), LabelTracking);
		c.Text(Fonts.Medium, labelSize, c.Units(new float2(min.X, textY)), Align.Left, Ink(166), label, tracking: LabelTracking, shadow: false);
		c.Text(Fonts.SemiBold, amountSize, c.Units(new float2(right, textY)), Align.Right, Ink(255), amount, tabular: true, shadow: false);

		var draw = ImGui.GetWindowDrawList();
		draw.AddLine(new float2(min.X, barY), new float2(right, barY), Ink(46), line);
		if (f > 0.001f)
			draw.AddLine(new float2(min.X, barY), new float2(min.X + width * f, barY), Theme.Resource(fillColor, 230), line);

		ImGui.InvisibleButton("##coloredfillbar", new float2(width, height));
		return ImGui.IsItemHovered();
	}

	const float LabelTracking = 1.6f;  // design units

	/// <summary>
	/// ConsoleStyle's colours (its *U32 properties, which have private setters): set while
	/// the part window draws, the game's put back after. A property a game update removes is
	/// skipped (logged once); the rest still apply.
	/// </summary>
	static class Palette
	{
		static readonly Dictionary<string, (Func<uint> Get, Action<uint> Set)?> Slots = [];
		static readonly Dictionary<string, uint> Saved = [];

		public static void Use(Func<IEnumerable<(string, ImColor8)>> colours)
		{
			if (Saved.Count == 0)
				Ensure();
			foreach (var (name, colour) in colours())
			{
				if (Slot(name) is not { } slot)
					continue;
				if (!Saved.ContainsKey(name))
					Saved[name] = slot.Get();
				slot.Set(Canvas.Pack(colour));
			}
		}

		public static void Restore()
		{
			foreach (var (name, value) in Saved)
				Slot(name)?.Set(value);
			Saved.Clear();
		}

		// The game fills its colours on first use; ours must not be overwritten by that.
		[MethodImpl(MethodImplOptions.NoInlining)]
		static void Ensure() => ConsoleStyle.EnsureInitialized();

		static (Func<uint> Get, Action<uint> Set)? Slot(string name)
		{
			if (Slots.TryGetValue(name, out var slot))
				return slot;
			var property = AccessTools.Property(typeof(ConsoleStyle), name);
			if (property?.GetMethod is { IsStatic: true } get && property.SetMethod is { } set && property.PropertyType == typeof(uint))
				slot = (get.CreateDelegate<Func<uint>>(), set.CreateDelegate<Action<uint>>());
			else
				Console.WriteLine($"ModernUI: ConsoleStyle.{name} not found, probably after a game update; the part window keeps the game's colour there");
			return Slots[name] = slot;
		}
	}
}

/// <summary>Which part is drawing its window, and the game's colours back after it (see PartWindowStyle).</summary>
[HarmonyPatch(typeof(Part), nameof(Part.OnDrawUi))]
static class PartWindowScope
{
	static bool _broken;

	static void Prefix(Part __instance)
	{
		if (_broken)
			return;
		try
		{
			PartWindowStyle.BeforePart(__instance);
		}
		catch (Exception e)
		{
			_broken = true;
			Failsafe.Report(nameof(PartWindowScope), e);
		}
	}

	// A finalizer runs even when the part's drawing throws, so the game's colours always come back.
	static Exception? Finalizer(Exception? __exception)
	{
		try
		{
			PartWindowStyle.AfterPart();
		}
		catch (Exception e)
		{
			_broken = true;
			Failsafe.Report(nameof(PartWindowScope), e);
		}
		return __exception;
	}
}

/// <summary>The part window's frame and title (see PartWindowStyle).</summary>
[HarmonyPatch]
static class PartWindowFrame
{
	static bool _broken;

	/// <summary>
	/// The BeginWindowCore that draws the window. KSA 2026.12.7 added a longer overload
	/// (with a collapse button) that the shorter one calls, so the longest is the one
	/// every window goes through once.
	/// </summary>
	static MethodBase TargetMethod() =>
		AccessTools.GetDeclaredMethods(typeof(ConsoleStyle))
			.Where(m => m.Name == "BeginWindowCore")
			.OrderByDescending(m => m.GetParameters().Length)
			.First();

	static void Prefix()
	{
		if (_broken)
			return;
		try
		{
			PartWindowStyle.BeforeWindow();
		}
		catch (Exception e)
		{
			_broken = true;
			Failsafe.Report(nameof(PartWindowFrame), e);
		}
	}

	static void Postfix(bool __result)
	{
		if (_broken)
			return;
		try
		{
			PartWindowStyle.AfterWindow(__result);
		}
		catch (Exception e)
		{
			_broken = true;
			Failsafe.Report(nameof(PartWindowFrame), e);
		}
	}
}

/// <summary>The part window's widget colours and font, on top of the game's (see PartWindowStyle).</summary>
[HarmonyPatch(typeof(ConsoleStyle), nameof(ConsoleStyle.PushWidgetStyle))]
static class PartWindowWidgets
{
	internal static bool Broken;

	static void Postfix()
	{
		if (Broken || !PartWindowStyle.Inside)
			return;
		try
		{
			PartWindowStyle.AfterPushWidgetStyle();
		}
		catch (Exception e)
		{
			Broken = true;
			Failsafe.Report(nameof(PartWindowWidgets), e);
		}
	}
}

/// <summary>Pops what PartWindowWidgets pushed, before the game pops its own.</summary>
[HarmonyPatch(typeof(ConsoleStyle), nameof(ConsoleStyle.PopWidgetStyle))]
static class PartWindowWidgetsPop
{
	static void Prefix()
	{
		if (!PartWindowStyle.Inside)
			return;
		try
		{
			PartWindowStyle.BeforePopWidgetStyle();
		}
		catch (Exception e)
		{
			PartWindowWidgets.Broken = true;
			Failsafe.Report(nameof(PartWindowWidgetsPop), e);
		}
	}
}

/// <summary>A tank's contents in the part window as the HUD's bars (see PartWindowStyle.FillBar).</summary>
[HarmonyPatch(typeof(ImGuiHelper), nameof(ImGuiHelper.ColoredFillBar))]
static class PartWindowBars
{
	static bool _broken;

	static bool Prefix(float fraction, float4? fillColor, ReadOnlySpan<char> name, ReadOnlySpan<char> value, ref bool __result)
	{
		if (_broken || !PartWindowStyle.Inside)
			return true;
		try
		{
			__result = PartWindowStyle.FillBar(fraction, fillColor, name, value);
			return false;
		}
		catch (Exception e)
		{
			_broken = true;
			Failsafe.Report(nameof(PartWindowBars), e);
			return true;
		}
	}
}

/// <summary>
/// Label and value rows in the part window (Inert Mass, Radiation...): the game draws them in
/// fixed greys, the label brighter than the value. Here the label is dim and the value bright,
/// in the HUD's colour, as the HUD's readouts.
/// </summary>
[HarmonyPatch(typeof(ImGuiHelper), nameof(ImGuiHelper.Draw2ColumnTextWidget),
	[typeof(ImString), typeof(ImString), typeof(byte4), typeof(byte4)])]
static class PartWindowRows
{
	static void Prefix(ref byte4 colorCol1, ref byte4 colorCol2)
	{
		if (!PartWindowStyle.Inside)
			return;
		colorCol1 = Bytes(Theme.Ink(166));
		colorCol2 = Bytes(Theme.Ink(255));
	}

	static byte4 Bytes(ImColor8 c) => Unsafe.As<ImColor8, byte4>(ref c);
}

/// <summary>
/// A labelled tick box (a tank's Propellant Use, a habitat's Supply Use) on one line. The
/// game's helper is made for a two-column table: label, next column, box. The part window
/// and menu call it outside one, where "next column" does nothing and the box drops to the
/// line below its label. There, and only there, this draws the box with its label after it
/// (clicking either ticks it); in a table, or in the game's "changed" colours, the game's
/// helper draws it as before.
/// </summary>
[HarmonyPatch(typeof(ImGuiHelper), nameof(ImGuiHelper.DrawCheckbox),
	[typeof(ImString), typeof(bool), typeof(bool)], [ArgumentType.Normal, ArgumentType.Ref, ArgumentType.Normal])]
static class PartWindowCheckboxes
{
	static bool _broken;

	static bool Prefix(ImString variable, ref bool value, bool isChanged, ref bool __result)
	{
		if (_broken || !PartWindowStyle.Inside || isChanged)
			return true;
		try
		{
			if (ImGui.GetColumnsCount() > 1)
				return true;
			string label = variable.ToString();
			__result = ImGui.Checkbox($"{label}###{label}", ref value);
			return false;
		}
		catch (Exception e)
		{
			_broken = true;
			Failsafe.Report(nameof(PartWindowCheckboxes), e);
			return true;
		}
	}
}

/// <summary>
/// The click menu's title (the part's name) in capitals and the HUD's colour. The game draws it
/// inline in Part.OnDrawUi, in its muted grey, the name as it is:
///   ImGui.PushStyleColor(ImGuiCol.Text, in ConsoleStyle.TextMuted);
///   ImGui.MenuItem(DisplayName);
/// This swaps those two values for PartWindowStyle.MenuTitleColour() and
/// MenuTitle(DisplayName), which give the game's own while the menu isn't being styled. That
/// grey is used nowhere else in Part.OnDrawUi. If the code no longer looks like this (a game
/// update), the method is left as it is and the title keeps the game's look (logged once).
/// </summary>
[HarmonyPatch(typeof(Part), nameof(Part.OnDrawUi))]
static class PartMenuTitle
{
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var muted = AccessTools.Field(typeof(ConsoleStyle), nameof(ConsoleStyle.TextMuted));
		var displayName = AccessTools.PropertyGetter(typeof(Part), nameof(Part.DisplayName));
		var colour = AccessTools.Method(typeof(PartWindowStyle), nameof(PartWindowStyle.MenuTitleColour));
		var title = AccessTools.Method(typeof(PartWindowStyle), nameof(PartWindowStyle.MenuTitle));

		int at = code.FindIndex(i => i.opcode == OpCodes.Ldsflda && Equals(i.operand, muted));
		int name = at < 0 ? -1 : code.FindIndex(at, i => i.Calls(displayName));
		// The name is passed a few instructions after the colour, before anything else is drawn.
		if (at < 0 || code.FindLastIndex(i => i.opcode == OpCodes.Ldsflda && Equals(i.operand, muted)) != at
			|| name < 0 || name - at > 4)
		{
			Console.WriteLine("ModernUI: the part menu's title is not where it was, probably after a game update; it keeps the game's look");
			return code;
		}
		code[at] = new CodeInstruction(OpCodes.Call, colour).MoveLabelsFrom(code[at]);
		code.Insert(name + 1, new CodeInstruction(OpCodes.Call, title));
		return code;
	}
}

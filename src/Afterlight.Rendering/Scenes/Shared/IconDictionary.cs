using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Shared;

public enum SemanticIconKind
{
    None = 0,
    Moon,
    MidnightStars,
    OrigamiFold,
    PaperSheet,
    StreetRoad,
    RoadBend,
    ConvergeMeet,
    WindowPane,
    WindowSeat,
    LanternLight,
    BookmarkSave,
    CompassNorth,
    OceanWave,
    HeartPulse,
    FlameSpark,
    RainDrop,
    ClockTime,
    MusicNote,
    TreeBranch,
    SparkStar
}

/// <summary>
/// Curated local semantic icon dictionary for Visual, Fisheye Visual, and Codestyle Visual scenes.
/// Matches concrete nouns and actions across English, demo lyrics, and common multilingual song vocabulary,
/// and renders crisp vector symbols with consistent stroke weight directly on <see cref="ID2D1DeviceContext"/>.
/// </summary>
public static class IconDictionary
{
    private static readonly Dictionary<string, SemanticIconKind> s_lexicon = new(StringComparer.OrdinalIgnoreCase)
    {
        // Demo vocabulary ("We fold the midnight into paper moons / Meet me where the street bends / I saved you a window seat / Leave the little light on")
        ["fold"] = SemanticIconKind.OrigamiFold,
        ["folded"] = SemanticIconKind.OrigamiFold,
        ["folding"] = SemanticIconKind.OrigamiFold,
        ["folds"] = SemanticIconKind.OrigamiFold,
        ["midnight"] = SemanticIconKind.MidnightStars,
        ["night"] = SemanticIconKind.MidnightStars,
        ["tonight"] = SemanticIconKind.MidnightStars,
        ["dark"] = SemanticIconKind.MidnightStars,
        ["dusk"] = SemanticIconKind.MidnightStars,
        ["paper"] = SemanticIconKind.PaperSheet,
        ["page"] = SemanticIconKind.PaperSheet,
        ["pages"] = SemanticIconKind.PaperSheet,
        ["letter"] = SemanticIconKind.PaperSheet,
        ["book"] = SemanticIconKind.PaperSheet,
        ["moon"] = SemanticIconKind.Moon,
        ["moons"] = SemanticIconKind.Moon,
        ["moonlight"] = SemanticIconKind.Moon,
        ["crescent"] = SemanticIconKind.Moon,
        ["lunar"] = SemanticIconKind.Moon,
        ["meet"] = SemanticIconKind.ConvergeMeet,
        ["meeting"] = SemanticIconKind.ConvergeMeet,
        ["together"] = SemanticIconKind.ConvergeMeet,
        ["cross"] = SemanticIconKind.ConvergeMeet,
        ["crossing"] = SemanticIconKind.ConvergeMeet,
        ["street"] = SemanticIconKind.StreetRoad,
        ["streets"] = SemanticIconKind.StreetRoad,
        ["road"] = SemanticIconKind.StreetRoad,
        ["roads"] = SemanticIconKind.StreetRoad,
        ["avenue"] = SemanticIconKind.StreetRoad,
        ["highway"] = SemanticIconKind.StreetRoad,
        ["lane"] = SemanticIconKind.StreetRoad,
        ["path"] = SemanticIconKind.StreetRoad,
        ["bend"] = SemanticIconKind.RoadBend,
        ["bends"] = SemanticIconKind.RoadBend,
        ["turn"] = SemanticIconKind.RoadBend,
        ["turns"] = SemanticIconKind.RoadBend,
        ["curve"] = SemanticIconKind.RoadBend,
        ["corner"] = SemanticIconKind.RoadBend,
        ["save"] = SemanticIconKind.BookmarkSave,
        ["saved"] = SemanticIconKind.BookmarkSave,
        ["keep"] = SemanticIconKind.BookmarkSave,
        ["kept"] = SemanticIconKind.BookmarkSave,
        ["hold"] = SemanticIconKind.BookmarkSave,
        ["held"] = SemanticIconKind.BookmarkSave,
        ["window"] = SemanticIconKind.WindowPane,
        ["windows"] = SemanticIconKind.WindowPane,
        ["glass"] = SemanticIconKind.WindowPane,
        ["mirror"] = SemanticIconKind.WindowPane,
        ["door"] = SemanticIconKind.WindowPane,
        ["home"] = SemanticIconKind.WindowPane,
        ["house"] = SemanticIconKind.WindowPane,
        ["room"] = SemanticIconKind.WindowPane,
        ["seat"] = SemanticIconKind.WindowSeat,
        ["seats"] = SemanticIconKind.WindowSeat,
        ["chair"] = SemanticIconKind.WindowSeat,
        ["sit"] = SemanticIconKind.WindowSeat,
        ["table"] = SemanticIconKind.WindowSeat,
        ["light"] = SemanticIconKind.LanternLight,
        ["lights"] = SemanticIconKind.LanternLight,
        ["lamp"] = SemanticIconKind.LanternLight,
        ["glow"] = SemanticIconKind.LanternLight,
        ["shine"] = SemanticIconKind.LanternLight,
        ["bright"] = SemanticIconKind.LanternLight,
        ["sun"] = SemanticIconKind.LanternLight,
        ["dawn"] = SemanticIconKind.LanternLight,
        ["morning"] = SemanticIconKind.LanternLight,

        // General song imagery + calibration & international tokens
        ["north"] = SemanticIconKind.CompassNorth,
        ["south"] = SemanticIconKind.CompassNorth,
        ["east"] = SemanticIconKind.CompassNorth,
        ["west"] = SemanticIconKind.CompassNorth,
        ["compass"] = SemanticIconKind.CompassNorth,
        ["far"] = SemanticIconKind.CompassNorth,
        ["world"] = SemanticIconKind.CompassNorth,
        ["coast"] = SemanticIconKind.OceanWave,
        ["sea"] = SemanticIconKind.OceanWave,
        ["ocean"] = SemanticIconKind.OceanWave,
        ["water"] = SemanticIconKind.OceanWave,
        ["wave"] = SemanticIconKind.OceanWave,
        ["waves"] = SemanticIconKind.OceanWave,
        ["river"] = SemanticIconKind.OceanWave,
        ["shore"] = SemanticIconKind.OceanWave,
        ["heart"] = SemanticIconKind.HeartPulse,
        ["hearts"] = SemanticIconKind.HeartPulse,
        ["love"] = SemanticIconKind.HeartPulse,
        ["loved"] = SemanticIconKind.HeartPulse,
        ["soul"] = SemanticIconKind.HeartPulse,
        ["feel"] = SemanticIconKind.HeartPulse,
        ["fire"] = SemanticIconKind.FlameSpark,
        ["flame"] = SemanticIconKind.FlameSpark,
        ["ember"] = SemanticIconKind.FlameSpark,
        ["burn"] = SemanticIconKind.FlameSpark,
        ["burning"] = SemanticIconKind.FlameSpark,
        ["warm"] = SemanticIconKind.FlameSpark,
        ["rain"] = SemanticIconKind.RainDrop,
        ["storm"] = SemanticIconKind.RainDrop,
        ["cloud"] = SemanticIconKind.RainDrop,
        ["clouds"] = SemanticIconKind.RainDrop,
        ["sky"] = SemanticIconKind.RainDrop,
        ["tear"] = SemanticIconKind.RainDrop,
        ["tears"] = SemanticIconKind.RainDrop,
        ["time"] = SemanticIconKind.ClockTime,
        ["clock"] = SemanticIconKind.ClockTime,
        ["hour"] = SemanticIconKind.ClockTime,
        ["hours"] = SemanticIconKind.ClockTime,
        ["forever"] = SemanticIconKind.ClockTime,
        ["wait"] = SemanticIconKind.ClockTime,
        ["song"] = SemanticIconKind.MusicNote,
        ["music"] = SemanticIconKind.MusicNote,
        ["sing"] = SemanticIconKind.MusicNote,
        ["sound"] = SemanticIconKind.MusicNote,
        ["voice"] = SemanticIconKind.MusicNote,
        ["tree"] = SemanticIconKind.TreeBranch,
        ["trees"] = SemanticIconKind.TreeBranch,
        ["branch"] = SemanticIconKind.TreeBranch,
        ["leaf"] = SemanticIconKind.TreeBranch,
        ["leaves"] = SemanticIconKind.TreeBranch,
        ["flower"] = SemanticIconKind.TreeBranch,
        ["rose"] = SemanticIconKind.TreeBranch,
        ["star"] = SemanticIconKind.SparkStar,
        ["stars"] = SemanticIconKind.SparkStar,
        ["dream"] = SemanticIconKind.SparkStar,
        ["dreams"] = SemanticIconKind.SparkStar,
        ["magic"] = SemanticIconKind.SparkStar,
        ["heaven"] = SemanticIconKind.SparkStar,

        // Non-Latin CJK & Arabic/Hebrew common song tokens for edge-case testing
        ["月"] = SemanticIconKind.Moon,
        ["夜"] = SemanticIconKind.MidnightStars,
        ["星"] = SemanticIconKind.SparkStar,
        ["光"] = SemanticIconKind.LanternLight,
        ["海"] = SemanticIconKind.OceanWave,
        ["愛"] = SemanticIconKind.HeartPulse,
        ["心"] = SemanticIconKind.HeartPulse,
        ["قمر"] = SemanticIconKind.Moon,
        ["نور"] = SemanticIconKind.LanternLight,
        ["ليل"] = SemanticIconKind.MidnightStars,
        ["אור"] = SemanticIconKind.LanternLight,
        ["לילה"] = SemanticIconKind.MidnightStars
    };

    public static bool TryMatch(string? rawWord, out SemanticIconKind icon)
    {
        icon = SemanticIconKind.None;
        if (string.IsNullOrWhiteSpace(rawWord))
        {
            return false;
        }

        string cleaned = StripPunctuation(rawWord);
        if (cleaned.Length == 0)
        {
            return false;
        }

        if (s_lexicon.TryGetValue(cleaned, out icon))
        {
            return true;
        }

        // Check CJK character containment when a multi-char token contains a known Kanji/Hanzi
        foreach (char c in cleaned)
        {
            if (c >= '\u4E00' && c <= '\u9FFF')
            {
                string single = c.ToString();
                if (s_lexicon.TryGetValue(single, out icon))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static SemanticIconKind MatchFirstInText(string? phraseText)
    {
        if (string.IsNullOrWhiteSpace(phraseText))
        {
            return SemanticIconKind.None;
        }

        string[] parts = phraseText.Split([' ', '\t', ',', '.', ';', ':', '!', '?', '(', ')', '"', '\''], StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in parts)
        {
            if (TryMatch(part, out SemanticIconKind kind))
            {
                return kind;
            }
        }
        return SemanticIconKind.None;
    }

    /// <summary>
    /// Draws the specified semantic vector icon centered at <paramref name="center"/> with diameter <paramref name="sizeDip"/>
    /// and consistent stroke weight <paramref name="strokeWidthDip"/>.
    /// </summary>
    public static void DrawIcon(
        ID2D1DeviceContext context,
        SemanticIconKind kind,
        Vector2 center,
        float sizeDip,
        Color4 color,
        float strokeWidthDip = 1.75f,
        bool drawSubtleFrame = true)
    {
        if (kind == SemanticIconKind.None || sizeDip <= 2f || color.A <= 0.005f)
        {
            return;
        }

        float r = sizeDip * 0.44f;
        float stroke = Math.Max(1.25f, strokeWidthDip);

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(color);
        using ID2D1StrokeStyle strokeStyle = context.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Round,
            EndCap = CapStyle.Round,
            LineJoin = LineJoin.Round
        });

        if (drawSubtleFrame)
        {
            Color4 frameFill = new(color.R, color.G, color.B, color.A * 0.10f);
            Color4 frameRing = new(color.R, color.G, color.B, color.A * 0.24f);
            using ID2D1SolidColorBrush fillBrush = context.CreateSolidColorBrush(frameFill);
            using ID2D1SolidColorBrush ringBrush = context.CreateSolidColorBrush(frameRing);
            float outerR = sizeDip * 0.52f;
            context.FillEllipse(new Ellipse(center, outerR, outerR), fillBrush);
            context.DrawEllipse(new Ellipse(center, outerR, outerR), ringBrush, Math.Max(1.0f, stroke * 0.6f));
        }

        switch (kind)
        {
            case SemanticIconKind.Moon:
                DrawCrescentMoon(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.MidnightStars:
                DrawMidnightStars(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.OrigamiFold:
                DrawOrigamiFold(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.PaperSheet:
                DrawPaperSheet(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.StreetRoad:
                DrawStreetRoad(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.RoadBend:
                DrawRoadBend(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.ConvergeMeet:
                DrawConvergeMeet(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.WindowPane:
                DrawWindowPane(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.WindowSeat:
                DrawWindowSeat(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.LanternLight:
                DrawLanternLight(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.BookmarkSave:
                DrawBookmarkSave(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.CompassNorth:
                DrawCompassNorth(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.OceanWave:
                DrawOceanWave(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.HeartPulse:
                DrawHeartPulse(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.FlameSpark:
                DrawFlameSpark(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.RainDrop:
                DrawRainDrop(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.ClockTime:
                DrawClockTime(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.MusicNote:
                DrawMusicNote(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.TreeBranch:
                DrawTreeBranch(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.SparkStar:
            default:
                DrawSparkStar(context, brush, strokeStyle, center, r, stroke);
                break;
        }
    }

    private static void DrawCrescentMoon(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 top = new(c.X + r * 0.12f, c.Y - r * 0.86f);
            Vector2 bottom = new(c.X + r * 0.12f, c.Y + r * 0.86f);
            sink.BeginFigure(top, FigureBegin.Hollow);
            // Outer crescent arc
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.96f, c.Y - r * 0.72f),
                Point2 = new Vector2(c.X - r * 0.96f, c.Y + r * 0.72f),
                Point3 = bottom
            });
            // Inner cutout curve
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.34f, c.Y + r * 0.46f),
                Point2 = new Vector2(c.X - r * 0.34f, c.Y - r * 0.46f),
                Point3 = top
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X + r * 0.46f, c.Y - r * 0.26f), sw * 0.75f, sw * 0.75f), brush);
    }

    private static void DrawMidnightStars(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        DrawFourPointDiamond(ctx, brush, style, new Vector2(c.X - r * 0.18f, c.Y + r * 0.08f), r * 0.72f, sw);
        DrawFourPointDiamond(ctx, brush, style, new Vector2(c.X + r * 0.48f, c.Y - r * 0.44f), r * 0.38f, sw * 0.85f);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X - r * 0.56f, c.Y - r * 0.48f), sw * 0.7f, sw * 0.7f), brush);
    }

    private static void DrawOrigamiFold(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        Vector2 top = new(c.X, c.Y - r * 0.86f);
        Vector2 right = new(c.X + r * 0.86f, c.Y - r * 0.05f);
        Vector2 bottom = new(c.X, c.Y + r * 0.86f);
        Vector2 left = new(c.X - r * 0.86f, c.Y - r * 0.05f);
        Vector2 mid = new(c.X + r * 0.16f, c.Y - r * 0.05f);

        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(top, FigureBegin.Hollow);
            sink.AddLine(right);
            sink.AddLine(bottom);
            sink.AddLine(left);
            sink.EndFigure(FigureEnd.Closed);

            sink.BeginFigure(top, FigureBegin.Hollow);
            sink.AddLine(mid);
            sink.AddLine(bottom);
            sink.EndFigure(FigureEnd.Open);

            sink.BeginFigure(left, FigureBegin.Hollow);
            sink.AddLine(right);
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawPaperSheet(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float w = r * 0.64f;
        float h = r * 0.82f;
        float fold = r * 0.38f;
        Vector2 tl = new(c.X - w, c.Y - h);
        Vector2 trFold = new(c.X + w - fold, c.Y - h);
        Vector2 trEdge = new(c.X + w, c.Y - h + fold);
        Vector2 br = new(c.X + w, c.Y + h);
        Vector2 bl = new(c.X - w, c.Y + h);
        Vector2 cornerIn = new(c.X + w - fold, c.Y - h + fold);

        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(tl, FigureBegin.Hollow);
            sink.AddLine(trFold);
            sink.AddLine(trEdge);
            sink.AddLine(br);
            sink.AddLine(bl);
            sink.EndFigure(FigureEnd.Closed);

            sink.BeginFigure(trFold, FigureBegin.Hollow);
            sink.AddLine(cornerIn);
            sink.AddLine(trEdge);
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
        ctx.DrawLine(new Vector2(c.X - w * 0.52f, c.Y + h * 0.08f), new Vector2(c.X + w * 0.52f, c.Y + h * 0.08f), brush, sw * 0.85f, style);
        ctx.DrawLine(new Vector2(c.X - w * 0.52f, c.Y + h * 0.44f), new Vector2(c.X + w * 0.25f, c.Y + h * 0.44f), brush, sw * 0.85f, style);
    }

    private static void DrawStreetRoad(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawLine(new Vector2(c.X - r * 0.28f, c.Y - r * 0.78f), new Vector2(c.X - r * 0.78f, c.Y + r * 0.78f), brush, sw, style);
        ctx.DrawLine(new Vector2(c.X + r * 0.28f, c.Y - r * 0.78f), new Vector2(c.X + r * 0.78f, c.Y + r * 0.78f), brush, sw, style);
        ctx.DrawLine(new Vector2(c.X, c.Y - r * 0.55f), new Vector2(c.X, c.Y - r * 0.18f), brush, sw * 0.85f, style);
        ctx.DrawLine(new Vector2(c.X, c.Y + r * 0.16f), new Vector2(c.X, c.Y + r * 0.64f), brush, sw * 0.85f, style);
    }

    private static void DrawRoadBend(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 start = new(c.X - r * 0.65f, c.Y + r * 0.75f);
            Vector2 end = new(c.X + r * 0.68f, c.Y - r * 0.62f);
            sink.BeginFigure(start, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.65f, c.Y - r * 0.15f),
                Point2 = new Vector2(c.X + r * 0.62f, c.Y + r * 0.25f),
                Point3 = end
            });
            sink.EndFigure(FigureEnd.Open);

            // Arrowhead at bend exit
            sink.BeginFigure(new Vector2(end.X - r * 0.42f, end.Y - r * 0.04f), FigureBegin.Hollow);
            sink.AddLine(end);
            sink.AddLine(new Vector2(end.X + r * 0.02f, end.Y + r * 0.42f));
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawConvergeMeet(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawEllipse(new Ellipse(new Vector2(c.X - r * 0.28f, c.Y), r * 0.52f, r * 0.52f), brush, sw, style);
        ctx.DrawEllipse(new Ellipse(new Vector2(c.X + r * 0.28f, c.Y), r * 0.52f, r * 0.52f), brush, sw, style);
    }

    private static void DrawWindowPane(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float w = r * 0.72f;
        float h = r * 0.78f;
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 bl = new(c.X - w, c.Y + h);
            Vector2 tl = new(c.X - w, c.Y - h * 0.15f);
            Vector2 tr = new(c.X + w, c.Y - h * 0.15f);
            Vector2 br = new(c.X + w, c.Y + h);
            sink.BeginFigure(bl, FigureBegin.Hollow);
            sink.AddLine(tl);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - w, c.Y - h * 1.05f),
                Point2 = new Vector2(c.X + w, c.Y - h * 1.05f),
                Point3 = tr
            });
            sink.AddLine(br);
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
        ctx.DrawLine(new Vector2(c.X, c.Y - h * 0.82f), new Vector2(c.X, c.Y + h), brush, sw * 0.85f, style);
        ctx.DrawLine(new Vector2(c.X - w, c.Y + h * 0.22f), new Vector2(c.X + w, c.Y + h * 0.22f), brush, sw * 0.85f, style);
    }

    private static void DrawWindowSeat(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        // Minimalist modernist lounge chair / window seat profile
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(c.X - r * 0.56f, c.Y - r * 0.78f), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X - r * 0.42f, c.Y + r * 0.15f));
            sink.AddLine(new Vector2(c.X + r * 0.62f, c.Y + r * 0.15f));
            sink.EndFigure(FigureEnd.Open);

            sink.BeginFigure(new Vector2(c.X - r * 0.56f, c.Y + r * 0.78f), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X - r * 0.36f, c.Y + r * 0.15f));
            sink.EndFigure(FigureEnd.Open);

            sink.BeginFigure(new Vector2(c.X + r * 0.44f, c.Y + r * 0.15f), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X + r * 0.58f, c.Y + r * 0.78f));
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawLanternLight(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float coreR = r * 0.36f;
        ctx.DrawEllipse(new Ellipse(c, coreR, coreR), brush, sw, style);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * (MathF.PI * 0.25f);
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            float inner = r * 0.56f;
            float outer = (i & 1) == 0 ? r * 0.90f : r * 0.76f;
            ctx.DrawLine(new Vector2(c.X + cos * inner, c.Y + sin * inner), new Vector2(c.X + cos * outer, c.Y + sin * outer), brush, sw * 0.9f, style);
        }
    }

    private static void DrawBookmarkSave(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float w = r * 0.56f;
        float h = r * 0.80f;
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(c.X - w, c.Y - h), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X + w, c.Y - h));
            sink.AddLine(new Vector2(c.X + w, c.Y + h));
            sink.AddLine(new Vector2(c.X, c.Y + h * 0.38f));
            sink.AddLine(new Vector2(c.X - w, c.Y + h));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawCompassNorth(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawEllipse(new Ellipse(c, r * 0.84f, r * 0.84f), brush, sw * 0.9f, style);
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(c.X, c.Y - r * 0.58f), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X + r * 0.24f, c.Y));
            sink.AddLine(new Vector2(c.X, c.Y + r * 0.58f));
            sink.AddLine(new Vector2(c.X - r * 0.24f, c.Y));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawOceanWave(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        for (int row = -1; row <= 1; row += 2)
        {
            float y = c.Y + row * r * 0.28f;
            using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink sink = geo.Open())
            {
                sink.BeginFigure(new Vector2(c.X - r * 0.78f, y), FigureBegin.Hollow);
                sink.AddBezier(new BezierSegment
                {
                    Point1 = new Vector2(c.X - r * 0.36f, y - r * 0.44f),
                    Point2 = new Vector2(c.X + r * 0.36f, y + r * 0.44f),
                    Point3 = new Vector2(c.X + r * 0.78f, y)
                });
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }
            ctx.DrawGeometry(geo, brush, sw, style);
        }
    }

    private static void DrawHeartPulse(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 bottom = new(c.X, c.Y + r * 0.76f);
            Vector2 topDip = new(c.X, c.Y - r * 0.24f);
            sink.BeginFigure(topDip, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.42f, c.Y - r * 0.86f),
                Point2 = new Vector2(c.X - r * 1.05f, c.Y - r * 0.05f),
                Point3 = bottom
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X + r * 1.05f, c.Y - r * 0.05f),
                Point2 = new Vector2(c.X + r * 0.42f, c.Y - r * 0.86f),
                Point3 = topDip
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawFlameSpark(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 tip = new(c.X + r * 0.06f, c.Y - r * 0.86f);
            Vector2 basePt = new(c.X, c.Y + r * 0.82f);
            sink.BeginFigure(tip, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X + r * 0.78f, c.Y - r * 0.20f),
                Point2 = new Vector2(c.X + r * 0.64f, c.Y + r * 0.76f),
                Point3 = basePt
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.68f, c.Y + r * 0.76f),
                Point2 = new Vector2(c.X - r * 0.64f, c.Y - r * 0.26f),
                Point3 = tip
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawRainDrop(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 tip = new(c.X, c.Y - r * 0.84f);
            Vector2 bottom = new(c.X, c.Y + r * 0.80f);
            sink.BeginFigure(tip, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X + r * 0.68f, c.Y - r * 0.05f),
                Point2 = new Vector2(c.X + r * 0.62f, c.Y + r * 0.78f),
                Point3 = bottom
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.62f, c.Y + r * 0.78f),
                Point2 = new Vector2(c.X - r * 0.68f, c.Y - r * 0.05f),
                Point3 = tip
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawClockTime(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawEllipse(new Ellipse(c, r * 0.84f, r * 0.84f), brush, sw, style);
        ctx.DrawLine(c, new Vector2(c.X, c.Y - r * 0.48f), brush, sw, style);
        ctx.DrawLine(c, new Vector2(c.X + r * 0.36f, c.Y + r * 0.20f), brush, sw, style);
    }

    private static void DrawMusicNote(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        Vector2 headL = new(c.X - r * 0.42f, c.Y + r * 0.44f);
        Vector2 headR = new(c.X + r * 0.34f, c.Y + r * 0.28f);
        ctx.DrawEllipse(new Ellipse(headL, r * 0.24f, r * 0.18f), brush, sw, style);
        ctx.DrawEllipse(new Ellipse(headR, r * 0.24f, r * 0.18f), brush, sw, style);
        ctx.DrawLine(new Vector2(headL.X + r * 0.22f, headL.Y), new Vector2(headL.X + r * 0.22f, c.Y - r * 0.56f), brush, sw, style);
        ctx.DrawLine(new Vector2(headR.X + r * 0.22f, headR.Y), new Vector2(headR.X + r * 0.22f, c.Y - r * 0.70f), brush, sw, style);
        ctx.DrawLine(new Vector2(headL.X + r * 0.22f, c.Y - r * 0.56f), new Vector2(headR.X + r * 0.22f, c.Y - r * 0.70f), brush, sw * 1.15f, style);
    }

    private static void DrawTreeBranch(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawLine(new Vector2(c.X - r * 0.45f, c.Y + r * 0.76f), new Vector2(c.X + r * 0.45f, c.Y - r * 0.68f), brush, sw, style);
        ctx.DrawLine(new Vector2(c.X - r * 0.08f, c.Y + r * 0.18f), new Vector2(c.X - r * 0.56f, c.Y - r * 0.22f), brush, sw, style);
        ctx.DrawLine(new Vector2(c.X + r * 0.14f, c.Y - r * 0.18f), new Vector2(c.X + r * 0.64f, c.Y - r * 0.04f), brush, sw, style);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X + r * 0.48f, c.Y - r * 0.72f), sw * 0.95f, sw * 0.95f), brush);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X - r * 0.58f, c.Y - r * 0.24f), sw * 0.85f, sw * 0.85f), brush);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X + r * 0.66f, c.Y - r * 0.04f), sw * 0.85f, sw * 0.85f), brush);
    }

    private static void DrawSparkStar(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        DrawFourPointDiamond(ctx, brush, style, c, r * 0.86f, sw);
    }

    private static void DrawFourPointDiamond(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float k = r * 0.26f;
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 top = new(c.X, c.Y - r);
            Vector2 right = new(c.X + r, c.Y);
            Vector2 bottom = new(c.X, c.Y + r);
            Vector2 left = new(c.X - r, c.Y);

            sink.BeginFigure(top, FigureBegin.Hollow);
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = new Vector2(c.X + k, c.Y - k), Point2 = right });
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = new Vector2(c.X + k, c.Y + k), Point2 = bottom });
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = new Vector2(c.X - k, c.Y + k), Point2 = left });
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = new Vector2(c.X - k, c.Y - k), Point2 = top });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static string StripPunctuation(string raw)
    {
        int start = 0;
        int end = raw.Length - 1;
        while (start <= end && (char.IsPunctuation(raw[start]) || char.IsWhiteSpace(raw[start]) || char.IsSymbol(raw[start])))
        {
            start++;
        }
        while (end >= start && (char.IsPunctuation(raw[end]) || char.IsWhiteSpace(raw[end]) || char.IsSymbol(raw[end])))
        {
            end--;
        }
        return start <= end ? raw.Substring(start, end - start + 1) : string.Empty;
    }
}

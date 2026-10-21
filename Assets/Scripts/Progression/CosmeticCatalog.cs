using System.Collections.Generic;
using UnityEngine;

namespace EchoRun
{
    public enum CosmeticCategory
    {
        OrbColor,
        Trail,
        Shape,
        Theme,
    }

    public enum TrailStyle
    {
        Classic,
        Comet,
        Dotted,
        Sparkle,
        Rainbow,
    }

    public enum OrbShape
    {
        Classic,
        Halo,
        Triangle,
        Square,
        Pulsar,
    }

    /// <summary>One unlockable look. Free items (price 0) are owned from the start; exclusive ones come from achievements.</summary>
    public class CosmeticItem
    {
        public readonly string Id;
        public readonly CosmeticCategory Category;
        public readonly string Name;

        /// <summary>Coins to buy it; 0 = free (owned from the start).</summary>
        public readonly int Price;

        /// <summary>Achievement that grants it (and the only way to get it), or null.</summary>
        public readonly string ExclusiveTo;

        public readonly Color Color;
        public readonly TrailStyle Trail;
        public readonly OrbShape Shape;

        /// <summary>Themes: border, floor, background and grid colours.</summary>
        public readonly Color Border;
        public readonly Color Floor;
        public readonly Color Background;
        public readonly Color Grid;

        public CosmeticItem(string id, CosmeticCategory category, string name, int price, string exclusiveTo = null,
            Color color = default, TrailStyle trail = TrailStyle.Classic, OrbShape shape = OrbShape.Classic,
            Color border = default, Color floor = default, Color background = default, Color grid = default)
        {
            Id = id;
            Category = category;
            Name = name;
            Price = price;
            ExclusiveTo = exclusiveTo;
            Color = color;
            Trail = trail;
            Shape = shape;
            Border = border;
            Floor = floor;
            Background = background;
            Grid = grid;
        }

        public bool IsFree => Price == 0 && ExclusiveTo == null;
    }

    /// <summary>
    /// Everything players can unlock: orb colours, trails, orb shapes and arena themes. Prices follow a "medium"
    /// pace (a good Classic run earns about 30-40 coins, a cheap item costs 60, the dearest 300). The violet echo
    /// never changes, so the danger colour stays readable whatever the player wears.
    /// </summary>
    public static class CosmeticCatalog
    {
        public const string DefaultColor = "color.cyan";
        public const string DefaultTrail = "trail.classic";
        public const string DefaultShape = "shape.classic";
        public const string DefaultTheme = "theme.neon";

        private static readonly CosmeticItem[] Items =
        {
            // Orb colours (no violet/purple: that is the echo's danger colour).
            new CosmeticItem(DefaultColor, CosmeticCategory.OrbColor, "CYAN", 0, color: new Color(0.25f, 0.96f, 1f)),
            new CosmeticItem("color.lime", CosmeticCategory.OrbColor, "LIME", 60, color: new Color(0.6f, 1f, 0.3f)),
            new CosmeticItem("color.gold", CosmeticCategory.OrbColor, "GOLD", 60, color: new Color(1f, 0.85f, 0.35f)),
            new CosmeticItem("color.rose", CosmeticCategory.OrbColor, "ROSE", 80, color: new Color(1f, 0.45f, 0.65f)),
            new CosmeticItem("color.white", CosmeticCategory.OrbColor, "WHITE", 100, color: new Color(0.95f, 0.97f, 1f)),
            new CosmeticItem("color.sunset", CosmeticCategory.OrbColor, "SUNSET", 100, color: new Color(1f, 0.55f, 0.25f)),
            new CosmeticItem("color.mint", CosmeticCategory.OrbColor, "MINT", 120, color: new Color(0.4f, 1f, 0.75f)),
            new CosmeticItem("color.blue", CosmeticCategory.OrbColor, "ELECTRIC", 120, color: new Color(0.3f, 0.55f, 1f)),
            new CosmeticItem("color.prism", CosmeticCategory.OrbColor, "PRISM", 0, "score1500", color: new Color(1f, 1f, 1f)),

            // Trails.
            new CosmeticItem(DefaultTrail, CosmeticCategory.Trail, "CLASSIC", 0, trail: TrailStyle.Classic),
            new CosmeticItem("trail.comet", CosmeticCategory.Trail, "COMET", 150, trail: TrailStyle.Comet),
            new CosmeticItem("trail.dotted", CosmeticCategory.Trail, "DOTTED", 200, trail: TrailStyle.Dotted),
            new CosmeticItem("trail.sparkle", CosmeticCategory.Trail, "SPARKLE", 250, trail: TrailStyle.Sparkle),
            new CosmeticItem("trail.rainbow", CosmeticCategory.Trail, "RAINBOW", 0, "survive60", trail: TrailStyle.Rainbow),

            // Orb shapes (none reuse the pickup shapes: hexagon cells, star sparks, diamond power-ups).
            new CosmeticItem(DefaultShape, CosmeticCategory.Shape, "CLASSIC", 0, shape: OrbShape.Classic),
            new CosmeticItem("shape.halo", CosmeticCategory.Shape, "HALO", 150, shape: OrbShape.Halo),
            new CosmeticItem("shape.triangle", CosmeticCategory.Shape, "TRIANGLE", 200, shape: OrbShape.Triangle),
            new CosmeticItem("shape.square", CosmeticCategory.Shape, "SQUARE", 200, shape: OrbShape.Square),
            new CosmeticItem("shape.pulsar", CosmeticCategory.Shape, "PULSAR", 0, "survive120", shape: OrbShape.Pulsar),

            // Arena themes.
            new CosmeticItem(DefaultTheme, CosmeticCategory.Theme, "NEON", 0,
                border: new Color(0.18f, 0.9f, 0.84f, 0.75f), floor: new Color(0.047f, 0.066f, 0.13f),
                background: new Color(0.027f, 0.035f, 0.075f), grid: new Color(0.35f, 0.55f, 1f, 0.045f)),
            new CosmeticItem("theme.sunset", CosmeticCategory.Theme, "SUNSET", 250,
                border: new Color(1f, 0.45f, 0.4f, 0.8f), floor: new Color(0.12f, 0.05f, 0.09f),
                background: new Color(0.07f, 0.025f, 0.05f), grid: new Color(1f, 0.5f, 0.45f, 0.05f)),
            new CosmeticItem("theme.ice", CosmeticCategory.Theme, "ICE", 300,
                border: new Color(0.75f, 0.92f, 1f, 0.8f), floor: new Color(0.06f, 0.1f, 0.16f),
                background: new Color(0.03f, 0.05f, 0.09f), grid: new Color(0.7f, 0.9f, 1f, 0.05f)),
            new CosmeticItem("theme.midnight", CosmeticCategory.Theme, "MIDNIGHT", 300,
                border: new Color(0.45f, 0.55f, 1f, 0.75f), floor: new Color(0.03f, 0.035f, 0.08f),
                background: new Color(0.012f, 0.015f, 0.04f), grid: new Color(0.45f, 0.5f, 1f, 0.04f)),
            new CosmeticItem("theme.toxic", CosmeticCategory.Theme, "TOXIC", 0, "hard45",
                border: new Color(0.55f, 1f, 0.3f, 0.8f), floor: new Color(0.04f, 0.09f, 0.05f),
                background: new Color(0.02f, 0.05f, 0.03f), grid: new Color(0.5f, 1f, 0.4f, 0.05f)),
        };

        public static IReadOnlyList<CosmeticItem> All => Items;

        public static CosmeticItem Get(string id)
        {
            foreach (CosmeticItem item in Items)
            {
                if (item.Id == id)
                {
                    return item;
                }
            }

            return null;
        }

        public static string DefaultFor(CosmeticCategory category)
        {
            switch (category)
            {
                case CosmeticCategory.OrbColor:
                    return DefaultColor;
                case CosmeticCategory.Trail:
                    return DefaultTrail;
                case CosmeticCategory.Shape:
                    return DefaultShape;
                default:
                    return DefaultTheme;
            }
        }

        /// <summary>Items of one category in catalogue order (allocates; for UI building, not per frame).</summary>
        public static List<CosmeticItem> InCategory(CosmeticCategory category)
        {
            var list = new List<CosmeticItem>();
            foreach (CosmeticItem item in Items)
            {
                if (item.Category == category)
                {
                    list.Add(item);
                }
            }

            return list;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// Adjustments and filters for the points of a paint layer (or of its mask): each makes new points from the old, as much as
    /// they are selected and by the amount chosen, so that it is seen before it is applied, and undone after as one step.
    /// The ways are the plain ones of any paint program, made here from their usual sums: Rec. 709's weights for lightness, a
    /// Gaussian blur as three box blurs, the unsharp mask for sharpening, Sobel's for edges; the twirl, the wave and the pinch
    /// each point taken from where the way moves it (between the four nearest points); clouds as fractal value noise; the median by Huang's running count; exposure in
    /// linear light, by sRGB's own sums.
    /// </summary>
    static class Adjust
    {
        public enum Way { Brightness, Hue, Levels, Invert, Grey, Posterize, Threshold, Blur, Sharpen, Noise, Pixelate, Edges, Emboss, Map, Balance, Motion, Twirl, Wave, Pinch, Clouds, Polar, Radial, Crystallize, Offset, Curves, Vibrance, Photo, Mixer, Exposure, Solarize, Shadows, Median, Equalize, Maximum, Minimum, Halftone, Flare, Selective, Spherize, Ripple, ZigZag, Shear, Wind, Diffuse, Tiles, Contour, Pointillize, Mezzotint, Fragment, Facet, Glowing, Extrude, OilPaint, DiffClouds, Fibers, Lighting, BoxBlur, SurfaceBlur, HighPass, Displace, OceanRipple, Glass, DiffuseGlow, Craquelure, Grain, MosaicTiles, Patchwork, StainedGlass, Texturizer,
            AccentedEdges, AngledStrokes, Crosshatch, DarkStrokes, InkOutlines, Spatter, SprayedStrokes, SumiE,
            ColoredPencil, Cutout, DryBrush, FilmGrain, Fresco, NeonGlow, PaintDaubs, PaletteKnife }

        public static readonly string[] Names =
        {
            "Brightness and contrast", "Hue, saturation and lightness", "Levels", "Invert", "Black and white", "Posterize", "Threshold",
            "Blur", "Unsharp mask", "Noise", "Pixelate", "Find edges", "Emboss", "Gradient map", "Colour balance", "Motion blur", "Twirl", "Wave",
            "Pinch or bulge", "Clouds", "Polar coordinates", "Radial blur", "Crystallize", "Offset", "Curves", "Vibrance",
            "Photo filter", "Channel mixer", "Exposure", "Solarize", "Shadows and highlights", "Median (dust and scratches)",
            "Equalize", "Maximum (the light spread)", "Minimum (the dark spread)", "Colour halftone", "Lens flare", "Selective colour",
            "Spherize", "Ripple", "Zigzag", "Shear",
            "Wind", "Diffuse", "Tiles", "Trace contour", "Pointillize", "Mezzotint", "Fragment", "Facet", "Glowing edges", "Extrude", "Oil paint",
            "Difference clouds", "Fibres", "Lighting effects", "Box blur", "Surface blur", "High pass", "Displace", "Ocean ripple", "Glass", "Diffuse glow",
            "Craquelure", "Grain", "Mosaic tiles", "Patchwork", "Stained glass", "Texturizer",
            "Accented edges", "Angled strokes", "Crosshatch", "Dark strokes", "Ink outlines", "Spatter", "Sprayed strokes", "Sumi-e",
            "Coloured pencil", "Cutout", "Dry brush", "Film grain", "Fresco", "Neon glow", "Paint daubs", "Palette knife",
        };
        public static readonly string[] Short =
            { "Brightness", "Hue", "Levels", "Invert", "Grey", "Posterize", "Threshold", "Blur", "Unsharp mask", "Noise", "Pixelate", "Edges", "Emboss", "Map", "Balance",
              "Motion", "Twirl", "Wave", "Pinch", "Clouds", "Polar", "Radial", "Crystallize", "Offset", "Curves", "Vibrance", "Photo", "Mixer",
              "Exposure", "Solarize", "Shadows", "Median", "Equalize", "Maximum", "Minimum", "Halftone", "Flare", "Selective",
              "Spherize", "Ripple", "Zigzag", "Shear", "Wind", "Diffuse", "Tiles", "Contour",
              "Pointillize", "Mezzotint", "Fragment", "Facet", "Glowing", "Extrude", "Oil paint", "Difference", "Fibres", "Lighting",
              "Box", "Surface", "High pass", "Displace", "Ocean ripple", "Glass", "Diffuse glow", "Craquelure", "Grain",
              "Mosaic tiles", "Patchwork", "Stained glass", "Texturizer", "Accented edges", "Angled strokes", "Crosshatch",
              "Dark strokes", "Ink outlines", "Spatter", "Sprayed strokes", "Sumi-e", "Coloured pencil", "Cutout", "Dry brush",
              "Film grain", "Fresco", "Neon glow", "Paint daubs", "Palette knife" };

        /// <summary>The ways in groups, as a paint program's menus: its adjustments, then its filters by kind (each group's
        /// filters as its menu has them, by name).</summary>
        public static readonly string[] Menus = { "Adjust", "Artistic", "Blur", "Brush strokes", "Distort", "Noise", "Pixelate", "Render", "Sharpen", "Stylize", "Texture", "Other" };
        static readonly Way[][] InMenus =
        {
            new[] { Way.Brightness, Way.Levels, Way.Curves, Way.Exposure, Way.Vibrance, Way.Hue, Way.Balance, Way.Grey, Way.Photo,
                Way.Mixer, Way.Invert, Way.Posterize, Way.Threshold, Way.Map, Way.Selective, Way.Shadows, Way.Equalize },
            new[] { Way.ColoredPencil, Way.Cutout, Way.DryBrush, Way.FilmGrain, Way.Fresco, Way.NeonGlow, Way.PaintDaubs, Way.PaletteKnife },
            new[] { Way.Blur, Way.BoxBlur, Way.Motion, Way.Radial, Way.SurfaceBlur },
            new[] { Way.AccentedEdges, Way.AngledStrokes, Way.Crosshatch, Way.DarkStrokes, Way.InkOutlines, Way.Spatter, Way.SprayedStrokes,
                Way.SumiE },
            new[] { Way.DiffuseGlow, Way.Displace, Way.Glass, Way.OceanRipple, Way.Pinch, Way.Polar, Way.Ripple, Way.Shear, Way.Spherize, Way.Twirl,
                Way.Wave, Way.ZigZag },
            new[] { Way.Noise, Way.Median },
            new[] { Way.Halftone, Way.Crystallize, Way.Facet, Way.Fragment, Way.Mezzotint, Way.Pixelate, Way.Pointillize },
            new[] { Way.Clouds, Way.DiffClouds, Way.Fibers, Way.Flare, Way.Lighting },
            new[] { Way.Sharpen },
            new[] { Way.Diffuse, Way.Emboss, Way.Extrude, Way.Edges, Way.Glowing, Way.OilPaint, Way.Solarize, Way.Tiles, Way.Contour,
                Way.Wind },
            new[] { Way.Craquelure, Way.Grain, Way.MosaicTiles, Way.Patchwork, Way.StainedGlass, Way.Texturizer },
            new[] { Way.HighPass, Way.Maximum, Way.Minimum, Way.Offset },
        };
        static string[][] shortIn;

        /// <summary>The ways of one of the menus, in its order.</summary>
        public static Way[] InMenu(int menu) => InMenus[Mathf.Clamp(menu, 0, InMenus.Length - 1)];

        /// <summary>The short names of one of the menus' ways, in its order.</summary>
        public static string[] ShortIn(int menu)
        {
            if (shortIn == null) shortIn = Array.ConvertAll(InMenus, ws => Array.ConvertAll(ws, x => Short[(int)x]));
            return shortIn[Mathf.Clamp(menu, 0, InMenus.Length - 1)];
        }

        /// <summary>Which of the menus a way is in.</summary>
        public static int MenuOf(Way w)
        {
            for (int m = 0; m < InMenus.Length; m++) if (Array.IndexOf(InMenus[m], w) >= 0) return m;
            return 0;
        }
        public static readonly string[] Help =
        {
            "Lighter or darker, and the darks and lights apart or together.",
            "The colours turned round the wheel, stronger or greyer, lighter or darker. Colourize makes all of it one hue.",
            "What is darkest made black and what is lightest white, the middle lighter or darker, and the black and white it ends in.",
            "Every colour its opposite.",
            "Grey, as light as each colour looks.",
            "Each of red, green and blue in so many steps only.",
            "Black where it is darker than the level, white where lighter.",
            "Soft, as through a lens out of focus.",
            "The edges between colours crisper (the unsharp mask): each colour moved away from the colour blurred round it, as much as the amount, as far as the radius; where it differs from that by less than the threshold (in levels of 255), left as it was, so that what is nearly flat stays smooth.",
            "Grain, light and dark, at random. A new throw of it with the button.",
            "In squares, each one colour.",
            "The edges between colours drawn dark on white.",
            "As if pressed into metal, lit from one side.",
            "Each colour by how light it is, along the gradient tool's colours: the darkest their start, the lightest their end (in the two colours, the colour into the second).",
            "The colours moved toward red or cyan, green or magenta, blue or yellow: most in the middle tones, the blacks and whites kept.",
            "Smeared along a line, as if moving fast: the angle it moves at, and how far.",
            "Turned about the layer's middle, the most at the middle and none at the edge of the round it turns in.",
            "In waves, as a flag in the wind: how far apart they are, how high, and how much lighter their crests and darker their troughs.",
            "Swelled out from the layer's middle, as seen through a lens, or (less than nothing) pinched in toward it.",
            "Soft clouds in the two colours (the brush's colour and the second), all over: how big, and how fine their detail. A new throw of them with the button.",
            "Wrapped round the layer's middle: its top at the middle and its bottom at the corners, so that stripes across become rings and stripes down become rays (a sunburst). The other way round unwraps it.",
            "Blurred round the layer's middle as if spinning, or toward it as if rushing in (zoom): the more, the further.",
            "In cells of one colour each, as crystals or stained glass: how big. A new throw of them with the button.",
            "Moved across and down by so many points, what goes off one side clear, or wrapped round onto the other (for a pattern that repeats).",
            "Each tone made lighter or darker along a smooth curve through five: what black, the darks, the middle, the lights and white become.",
            "Colours made stronger or greyer, the greyer ones the most (vibrance), or all alike (saturation).",
            "As if through a coloured glass: the colour (the brush's, or the layer's own) laid over it, as much as the density.",
            "Each of red, green and blue made from so much of each of the three, as a share of it (100 % is as it was).",
            "As if the picture were taken with more light or less: the exposure in stops (each twice the light of the last), the darks raised or lowered (offset), and the middle tones lighter or darker (gamma). Worked out in the light's own measure (linear), as a camera's.",
            "Tones lighter than the level turned back the other way, as a print fogged with light while it develops: the lightest made dark. Stretched, the level made white.",
            "Darks lightened where what is about them is dark, and lights darkened where it is light, so that what is lost in shadow or glare shows again: how much of each, and how far about each point is looked at.",
            "Each colour the middle one of those about it: specks and scratches smaller than the radius gone, edges kept. With a threshold, only points that stand out from those about them by more than it are changed (dust and scratches).",
            "Tones spread evenly from black to white, as many points of each lightness as of any other, so that a dull or dark picture uses the whole range. Only from what is selected, if a part is.",
            "Each colour the lightest of those about it, within the radius: light parts grow and dark lines thin. On a clear layer, what is painted spreads out (a mask's white grows). Round, or square.",
            "Each colour the darkest of those about it, within the radius: dark parts grow and light lines thin. On a clear layer, what is painted shrinks in from its edges (a mask's white is choked). Round, or square.",
            "Printed in dots, as a newspaper is: cyan, magenta, yellow and black, each in rows of dots at its own angle as a printer's screens lie, each dot as big as its ink is strong there. Or black dots alone, as dark as the picture is.",
            "A bright light as a camera's lens sees it: a white core in a warm glow, rays about it, a faint ring, and along the line from it through the middle the lens's own reflections of it, round and six-sided. Click on the flag to put it there (or across and down), and how bright, how big, how strong its reflections and how many rays.",
            "One range of colours changed and not the others, by the amounts of a printer's inks: the reds, yellows, greens, cyans, blues, magentas, whites, middle greys (neutrals) or blacks given more or less cyan, magenta, yellow or black, each of the nine kept as it is set. By a share of the ink already there, or (absolute) by as much as the amount.",
            "Wrapped round a ball, as a globe's map is: the middle swelled toward you and the edges bent away, within the oval the layer fills (less than nothing: pressed into a bowl). Across only or down only, round a drum.",
            "Rippled as water's face is: each point moved a little across and down by small waves both ways, more or fewer of them as they are small, middling or large.",
            "Rings of ripples from the layer's middle, as a stone thrown into a pond makes: each point moved out and in, round and back, or both, by as many ridges as set, less toward the round's edge and none beyond it.",
            "Bent along a curve from top to foot: each row moved across by as much as the curve is out at it, the curve through the top's, the middle's and the foot's amounts. What comes in at a side is the edge's own points again, or wrapped round from the other side.",
            "Light blown across in thin streaks, as by wind: each light point carried over the darker ones downwind of it, fading, each row's streak as long as a throw says (Blast longer, Stagger begun a few points away from where it came from).",
            "Each point taken from one near it, thrown at random within the spread: any (Normal), only a darker one (Darken only), only a lighter one (Lighten only), or the most like it of four (Anisotropic: moved along the layer's edges, not across them), so that its edges look unfocused.",
            "Cut into square tiles, as many down the flag as set, each moved at random by up to the offset (a share of a tile); between them clear, the colour, the second colour, the layer turned about, or the layer as it was.",
            "White, with a thin line where each of the red, green and blue crosses the level, as a contour map's: on the points under it (Lower) or over it (Upper). A line of all three is black; Invert after it for coloured lines on black.",
            "Dots of the layer's own colours at random places about a cell apart, as a pointillist painting: each the mean of what is under it and a little changed, as a painter's dabs are, laid one over another. Between them the second colour, as a canvas, or nothing.",
            "Made of black and white alone, or of the strongest colours (each of red, green and blue all or nothing), as an old engraving's tones: each point on at random as often as it is light, in fine, medium, grainy or coarse dots, or in short, medium or long lines across or strokes aslant.",
            "Copies of the layer, as many as set, moved apart round a circle by the distance and averaged, as a picture shaken while it was taken.",
            "Like colours clumped into flat blocks, as a painting's: each point the mean of the most even of the four squares that meet at it, so that the edges between colours stay sharp.",
            "The edges between colours made to glow, as neon on black: wherever red, green or blue changes, after the layer is smoothed as much as set (smoother, fewer and softer edges), as wide and as bright as set. Where the layer is clear, the glow alone.",
            "Cut into squares of the size and each raised toward you as a block or a pyramid, as tall as the depth at random or as it is light, seen from above the flag's middle, so that those further out show their sides, all lit from the top left. A block's front is the picture raised, or its square's one colour; squares with nothing painted stay flat, and those the layer's edges cut too, if set.",
            "Painted in oils: the colours drawn along brush strokes that follow the edges between colours (and wander where there are none), the strokes as long as the cleanliness says and the colours as blended as the stylization says; the paint as thick as the scale says and grooved by the bristles as much as set, lit from the angle and shining as much as set.",
            "Clouds in the two colours (the brush's), taken from the layer's colours as a difference: each of red, green and blue the one less the other, never below naught, so that with black and white the layer is as it was where the clouds are black and turned to its opposite where they are white. Applied again and again (each time other clouds), veins as of marble. Where nothing is painted, the clouds alone, unless only where it is painted.",
            "Fibres down the layer in the two colours (the brush's), as a woven cloth's or a grain: the less the variance, the longer the streaks of each colour, the more, the shorter and more varied; the less the strength, the softer and more spread the fibres, the more, the starker and more stringy. They take the layer's place (only where it is painted, if set).",
            "Lit by one light: a spot (an oval beam along the angle, its brightest part as wide as the hotspot), a point (a bulb above the flag, shining all round as far as the size) or a light from far away (along the angle, as the sun), as bright as the intensity (50 as it was, 100 the brightest, below naught taking light away) and the exposure, with a room's light about it (the ambience), a shine from matte to glossy, as plastic (in the light's colour) or as metal (in the layer's), and the layer raised by a texture of its own lightness, red, green, blue or paint, as high as set. Click on the flag to put the light there.",
            "Each point the average of all those round it, as far as the radius each way (a square of them, each counted alike): a flatter softness than the blur's, which is as a lens's.",
            "Soft where the colours are near alike and sharp where they are not: each point the average of those round it, as far as the radius, the nearer to it in colour the more, those that differ from it by the threshold or more (in levels of 255) left out; so a grain or noise is smoothed away and the edges between colours kept.",
            "The edges alone, the rest a middle grey: each point less the layer blurred round it, as far as the radius (the less, the finer the edges kept); grey takes its lightness alone. On a copy of a layer, set to overlay (or soft light) over it, it sharpens it.",
            "Each point moved by a map: across as far as the map's red is from a middle grey and down as far as its green (with lightness, both ways by its lightness), at a hundred per cent 128 points at most, lighter one way and darker the other. The map: two clouds (one across, one down), the layer's own colours, or the nearest paint layer under it, stretched or tiled to the layer. What comes from past the edges wrapped round from the other side, or the edge's own.",
            "As if under water: small waves at random across the layer's face, as large as the ripple size, bending each point's place as their slopes do, as much as the magnitude.",
            "As if seen through glass: of blocks, a canvas's weave, frost or tiny lenses, as large as the scaling, its face as smooth as set (the smoother, the broader the bends), each point's place bent as the glass slopes there, as far as the distortion (inverted, the other way).",
            "As if seen through a soft diffusing glass: a glow of the brush's second colour over the lightest parts and a little about them (the more the clear amount, the lighter a part must be to glow), as strong as the glow amount and speckled as grainy as set.",
            "As if painted on a plaster raised in relief: a fine net of cracks as far apart as the spacing, following the layer's shapes (its light and dark bend them), as deep as set, lit from the top left as bright as the brightness.",
            "A grain over the layer, of one of ten kinds: regular, soft, sprinkles (points of the brush's second colour), clumped, contrasty, enlarged, stippled (dots of its own colours on the second colour), horizontal, vertical or speckle; as strong as the intensity, the layer as stark as the contrast.",
            "As if made of small square tiles as large as the tile size, each a little out of place, turned a little and a shade of its own, their edges bevelled, with grout between them as wide as set (dark, or the more the lighten grout, light).",
            "In squares as large as set, each filled with the colour most of it has, raised or sunk at random as much as the relief, lit from the top left.",
            "Cells of one colour each (the colour most of each has, as real glass is), as large as the cell size, outlined in lead of the brush's colour as thick as the border, lit from behind in the middle as much as the light intensity.",
            "As if painted on a texture: canvas, brick, burlap or sandstone, as large as the scaling, raised as much as the relief and lit from the side chosen (inverted, its high and low swapped).",
            "The layer smoothed as much as the smoothness and its edges drawn over as wide as the edge width: as light as chalk the higher the edge brightness, as dark as ink the lower (at 25, neither).",
            "Painted again in diagonal strokes of its own colours as long as the stroke length, the lighter parts' going up to the right and the darker parts' down to the right (the direction balance moves the line between them: at 0 all go down, at 100 all up), as crisp as the sharpness.",
            "Fine strokes both ways on the diagonals over the layer, as if hatched in pencil, each a little lighter or darker: its details kept and its edges roughened; as long as the stroke length, as crisp as the sharpness, laid over as many times as the strength.",
            "The dark parts painted nearer black in short, tight strokes and the light parts nearer white in long ones, the two crossing; the balance moves the line between dark and light, and the black and white intensities say how far each goes.",
            "Drawn again as with a pen: its edges outlined in ink and short strokes as long as the stroke length over its details, the dark parts as dark as the dark intensity and the light parts as light as the light intensity.",
            "As if sprayed with a spatter airbrush: each point from one near it at random, as far as the spray radius, in fine drops or, the more the smoothness, larger blots.",
            "Painted again in its own colours with sprayed strokes all one way (up or down to the right, across or down), as long as the stroke length and scattered as far as the spray radius.",
            "As if painted with a wet brush full of black ink on rice paper: broad soft strokes up to the right as wide as the stroke width, the darks soaking out the more the stroke pressure, with rich blacks and soft blurred edges, the contrast raised as set.",
            "Drawn again in coloured pencil on paper of the brush's second colour (as light as the paper brightness: black at naught, the colour itself at 50): strokes of its own colours as wide as the pencil width, mostly down to the right, laid thick at its edges and details as the stroke pressure says, the paper showing where it is smooth.",
            "As if made of roughly cut pieces of coloured paper: its lightness in as many levels as set, each piece filled with its own mean colour; the edges simpler the more the edge simplicity, and nearer the layer's own the more the edge fidelity.",
            "Painted again with a dry brush, between oil and watercolour: like colours gathered into patches as large as the brush size, their lights and darks kept as the brush detail says, with a grain as the texture.",
            "An even grain over it as strong as the grain, as film's, its tones a little faded (the blacks lifted, the whites dimmed); its lighter parts (the more of them the larger the highlight area) with a smoother grain, made lighter and richer as the intensity says.",
            "Painted roughly in short, round dabs, as on plaster: like colours gathered into patches as large as the brush size, dark edges round its details and the colours starker, the lights lighter and the darks darker; the brush detail keeps more of its edges, the texture a grain.",
            "Made over in the brush's two colours with a glow, softened: its edges and details from the first colour to the second about a dark middle, and the glow colour shining out of its shadows as bright as the glow brightness; the larger the glow size, the further the glow reaches into the lights.",
            "As if dabbed with a brush as large as the brush size, each dab one of the lighter colours round it, made as crisp as the sharpness; the brush type simple, light or dark rough, wide sharp, wide blurry or sparkle (with glints of light).",
            "As if laid on thinly with a palette knife: like colours pressed into flat patches with crisp edges, as large as the stroke size and finer the more the stroke detail, their edges as soft as the softness.",
        };

        public sealed class Knob
        {
            public readonly string name, unit;
            public readonly float min, max, start;
            public readonly bool whole;
            public readonly string[] names;     // (a knob that picks one of these, by its number)
            public Knob(string name, float min, float max, float start, string unit = "", bool whole = false)
            {
                this.name = name; this.min = min; this.max = max; this.start = start; this.unit = unit; this.whole = whole;
            }
            public Knob(string name, string[] names) : this(name, 0f, names.Length - 1, 0f, "", true) { this.names = names; }
            public Knob(string name, string[] names, int start) : this(name, 0f, names.Length - 1, start, "", true) { this.names = names; }
            public string Show(float v) => names != null ? names[Mathf.Clamp((int)Math.Round(v), 0, names.Length - 1)]
                : (whole ? v.ToString("F0") : Math.Abs(v) >= 10f ? v.ToString("F0") : v.ToString("F1")) + unit;
        }

        /// <summary>The selective colour's nine colours, in the order of its knobs.</summary>
        public static readonly string[] SelectiveColours = { "Reds", "Yellows", "Greens", "Cyans", "Blues", "Magentas", "Whites", "Neutrals", "Blacks" };

        /// <summary>The selective colour's knobs: which colours are shown, then cyan, magenta, yellow and black for each of the nine.</summary>
        static Knob[] SelectiveKnobs()
        {
            var k = new Knob[1 + 9 * 4];
            k[0] = new Knob("Colours", SelectiveColours);
            string[] inks = { "Cyan", "Magenta", "Yellow", "Black" };
            for (int c = 0; c < 9; c++)
                for (int i = 0; i < 4; i++) k[1 + c * 4 + i] = new Knob(inks[i], -100f, 100f, 0f, "%", true);
            return k;
        }

        public static readonly Knob[][] Knobs =
        {
            new[] { new Knob("Brightness", -100f, 100f, 0f, "", true), new Knob("Contrast", -100f, 100f, 0f, "", true) },
            new[] { new Knob("Hue", -180f, 180f, 0f, "°", true), new Knob("Saturation", -100f, 100f, 0f, "", true), new Knob("Lightness", -100f, 100f, 0f, "", true) },
            new[]
            {
                new Knob("Black in", 0f, 254f, 0f, "", true), new Knob("White in", 1f, 255f, 255f, "", true), new Knob("Middle", 0.1f, 9.9f, 1f),
                new Knob("Black out", 0f, 255f, 0f, "", true), new Knob("White out", 0f, 255f, 255f, "", true),
            },
            new Knob[0],
            new Knob[0],
            new[] { new Knob("Steps", 2f, 16f, 4f, "", true) },
            new[] { new Knob("Level", 1f, 255f, 128f, "", true) },
            new[] { new Knob("Radius", 0.5f, 32f, 4f, " px") },
            new[] { new Knob("Amount", 0f, 500f, 100f, "%", true), new Knob("Radius", 0.5f, 64f, 1.5f, " px"), new Knob("Threshold", 0f, 255f, 0f, "", true) },
            new[] { new Knob("Amount", 0f, 100f, 20f, "%", true) },
            new[] { new Knob("Square", 2f, 64f, 8f, " px", true) },
            new Knob[0],
            new[] { new Knob("Angle", -180f, 180f, 135f, "°", true), new Knob("Height", 1f, 10f, 2f, " px", true), new Knob("Amount", 1f, 500f, 100f, "%", true) },
            new Knob[0],
            new[] { new Knob("Cyan, red", -100f, 100f, 0f, "", true), new Knob("Magenta, green", -100f, 100f, 0f, "", true), new Knob("Yellow, blue", -100f, 100f, 0f, "", true) },
            new[] { new Knob("Angle", -180f, 180f, 0f, "°", true), new Knob("Distance", 1f, 64f, 16f, " px", true) },
            new[] { new Knob("Angle", -720f, 720f, 180f, "°", true), new Knob("Size", 5f, 100f, 100f, "%", true) },
            new[] { new Knob("Apart", 8f, 512f, 128f, " px", true), new Knob("Height", 0f, 48f, 10f, " px", true), new Knob("Shading", 0f, 100f, 40f, "%", true) },
            new[] { new Knob("Amount", -100f, 100f, 50f, "", true), new Knob("Size", 5f, 100f, 100f, "%", true) },
            new[] { new Knob("Size", 4f, 256f, 64f, " px", true), new Knob("Detail", 1f, 8f, 5f, "", true) },
            new Knob[0],
            new[] { new Knob("Amount", 1f, 100f, 20f, "", true) },
            new[] { new Knob("Size", 4f, 64f, 12f, " px", true) },
            new[] { new Knob("Across", -256f, 256f, 64f, " px", true), new Knob("Down", -160f, 160f, 0f, " px", true) },
            new[] { new Knob("Black", 0f, 100f, 0f, "%", true), new Knob("Darks", 0f, 100f, 25f, "%", true), new Knob("Middle", 0f, 100f, 50f, "%", true),
                    new Knob("Lights", 0f, 100f, 75f, "%", true), new Knob("White", 0f, 100f, 100f, "%", true) },
            new[] { new Knob("Vibrance", -100f, 100f, 0f, "", true), new Knob("Saturation", -100f, 100f, 0f, "", true) },
            new[] { new Knob("Density", 0f, 100f, 25f, "%", true) },
            new[] { new Knob("Red: red", -200f, 200f, 100f, "%", true), new Knob("Red: green", -200f, 200f, 0f, "%", true), new Knob("Red: blue", -200f, 200f, 0f, "%", true),
                    new Knob("Green: red", -200f, 200f, 0f, "%", true), new Knob("Green: green", -200f, 200f, 100f, "%", true), new Knob("Green: blue", -200f, 200f, 0f, "%", true),
                    new Knob("Blue: red", -200f, 200f, 0f, "%", true), new Knob("Blue: green", -200f, 200f, 0f, "%", true), new Knob("Blue: blue", -200f, 200f, 100f, "%", true) },
            new[] { new Knob("Exposure", -5f, 5f, 0f), new Knob("Offset", -50f, 50f, 0f, "", true), new Knob("Gamma", 0.1f, 9.9f, 1f) },
            new[] { new Knob("Level", 1f, 254f, 128f, "", true) },
            new[] { new Knob("Shadows", 0f, 100f, 35f, "%", true), new Knob("Highlights", 0f, 100f, 0f, "%", true), new Knob("Radius", 1f, 200f, 30f, " px", true) },
            new[] { new Knob("Radius", 1f, 16f, 2f, " px", true), new Knob("Threshold", 0f, 255f, 0f, "", true) },
            new Knob[0],
            new[] { new Knob("Radius", 1f, 32f, 2f, " px", true) },
            new[] { new Knob("Radius", 1f, 32f, 2f, " px", true) },
            new[] { new Knob("Dot size", 2f, 32f, 6f, " px", true), new Knob("Angle", 0f, 90f, 45f, "°", true) },
            new[] { new Knob("Across", 0f, 100f, 30f, "%", true), new Knob("Down", 0f, 100f, 30f, "%", true), new Knob("Brightness", 10f, 300f, 100f, "%", true),
                    new Knob("Size", 20f, 300f, 100f, "%", true), new Knob("Reflections", 0f, 100f, 50f, "%", true), new Knob("Rays", 0f, 24f, 8f, "", true) },
            SelectiveKnobs(),
            new[] { new Knob("Amount", -100f, 100f, 100f, "%", true), new Knob("Round", new[] { "Both ways", "Across only", "Down only" }) },
            new[] { new Knob("Amount", -400f, 400f, 100f, "%", true), new Knob("Size", new[] { "Small", "Middling", "Large" }) },
            new[] { new Knob("Amount", -100f, 100f, 30f, "%", true), new Knob("Ridges", 1f, 20f, 5f, "", true),
                    new Knob("Moved", new[] { "Pond ripples", "Out from the middle", "Round the middle" }) },
            new[] { new Knob("Top", -256f, 256f, 0f, " px", true), new Knob("Middle", -256f, 256f, 64f, " px", true), new Knob("Foot", -256f, 256f, 0f, " px", true) },
            new[] { new Knob("Strength", new[] { "Wind", "Blast", "Stagger" }), new Knob("From", new[] { "The left", "The right" }) },
            new[] { new Knob("Mode", new[] { "Normal", "Darken only", "Lighten only", "Anisotropic" }), new Knob("Spread", 1f, 8f, 2f, " px", true) },
            new[] { new Knob("Tiles", 1f, 99f, 10f, "", true), new Knob("Offset", 1f, 99f, 10f, "%", true),
                    new Knob("Between", new[] { "Clear", "The colour", "The second colour", "Turned about", "As it was" }) },
            new[] { new Knob("Level", 0f, 255f, 128f, "", true), new Knob("Edge", new[] { "Lower", "Upper" }) },
            new[] { new Knob("Cell size", 3f, 64f, 8f, " px", true) },
            new[] { new Knob("Kind", new[] { "Fine dots", "Medium dots", "Grainy dots", "Coarse dots", "Short lines", "Medium lines", "Long lines",
                    "Short strokes", "Medium strokes", "Long strokes" }) },
            new[] { new Knob("Copies", 2f, 16f, 4f, "", true), new Knob("Apart", 1f, 64f, 4f, " px", true), new Knob("Angle", 0f, 360f, 45f, "°", true) },
            new[] { new Knob("Size", 1f, 8f, 2f, " px", true) },
            new[] { new Knob("Width", 1f, 14f, 2f, " px", true), new Knob("Brightness", 0f, 20f, 6f, "", true), new Knob("Smoothness", 1f, 15f, 5f, "", true) },
            new[] { new Knob("Kind", new[] { "Blocks", "Pyramids" }), new Knob("Size", 2f, 255f, 30f, " px", true), new Knob("Depth", 1f, 255f, 30f, " px", true),
                    new Knob("Heights", new[] { "At random", "By lightness" }), new Knob("Fronts", new[] { "The picture", "One colour" }) },
            new[] { new Knob("Stylization", 0f, 10f, 4f, "", false), new Knob("Cleanliness", 0f, 10f, 5f, "", false), new Knob("Scale", 0f, 10f, 4f, "", false),
                    new Knob("Bristle detail", 0f, 10f, 4f, "", false), new Knob("Angle", 0f, 360f, 135f, "°", true), new Knob("Shine", 0f, 10f, 3f, "", false) },
            new[] { new Knob("Size", 4f, 256f, 64f, " px", true), new Knob("Detail", 1f, 8f, 5f, "", true) },
            new[] { new Knob("Variance", 1f, 64f, 16f, "", true), new Knob("Strength", 1f, 64f, 4f, "", true) },
            new[] { new Knob("Across", 0f, 100f, 50f, "%", true), new Knob("Down", 0f, 100f, 40f, "%", true), new Knob("Light", new[] { "Spot", "Point", "From far away" }),
                    new Knob("Angle", 0f, 360f, 300f, "°", true), new Knob("Size", 10f, 200f, 80f, "%", true), new Knob("Hotspot", 0f, 100f, 50f, "%", true),
                    new Knob("Intensity", -100f, 100f, 50f, "", true), new Knob("Exposure", -100f, 100f, 0f, "", true), new Knob("Gloss", -100f, 100f, 0f, "", true),
                    new Knob("Metallic", -100f, 100f, 0f, "", true), new Knob("Ambience", -100f, 100f, 8f, "", true),
                    new Knob("Texture", new[] { "None", "Lightness", "Red", "Green", "Blue", "Paint" }), new Knob("Height", 0f, 100f, 50f, "", true) },
            new[] { new Knob("Radius", 1f, 64f, 4f, " px", true) },
            new[] { new Knob("Radius", 1f, 32f, 5f, " px", true), new Knob("Threshold", 2f, 255f, 15f, "", true) },
            new[] { new Knob("Radius", 0.5f, 64f, 10f, " px") },
            new[] { new Knob("Across", -200f, 200f, 10f, "%", true), new Knob("Down", -200f, 200f, 10f, "%", true),
                    new Knob("Map", new[] { "Clouds", "Its own colours", "The paint layer under it" }), new Knob("Fit", new[] { "Stretched", "Tiled" }),
                    new Knob("Past the edges", new[] { "Wrapped round", "The edge's own" }), new Knob("Size", 4f, 256f, 64f, " px", true) },
            new[] { new Knob("Ripple size", 1f, 15f, 9f, "", true), new Knob("Ripple magnitude", 0f, 20f, 9f, "", true) },
            new[] { new Knob("Distortion", 0f, 20f, 5f, "", true), new Knob("Smoothness", 1f, 15f, 3f, "", true),
                    new Knob("Texture", new[] { "Blocks", "Canvas", "Frosted", "Tiny lens" }, 2), new Knob("Scaling", 50f, 200f, 100f, "%", true) },
            new[] { new Knob("Graininess", 0f, 10f, 6f, "", true), new Knob("Glow amount", 0f, 20f, 10f, "", true), new Knob("Clear amount", 0f, 20f, 15f, "", true) },
            new[] { new Knob("Crack spacing", 2f, 100f, 15f, " px", true), new Knob("Crack depth", 0f, 10f, 6f, "", true), new Knob("Crack brightness", 0f, 10f, 9f, "", true) },
            new[] { new Knob("Intensity", 0f, 100f, 40f, "", true), new Knob("Contrast", 0f, 100f, 50f, "", true),
                    new Knob("Grain type", new[] { "Regular", "Soft", "Sprinkles", "Clumped", "Contrasty", "Enlarged", "Stippled", "Horizontal", "Vertical", "Speckle" }) },
            new[] { new Knob("Tile size", 2f, 100f, 12f, " px", true), new Knob("Grout width", 1f, 15f, 3f, " px", true), new Knob("Lighten grout", 0f, 10f, 9f, "", true) },
            new[] { new Knob("Square size", 0f, 10f, 4f, "", true), new Knob("Relief", 0f, 25f, 8f, "", true) },
            new[] { new Knob("Cell size", 2f, 50f, 10f, "", true), new Knob("Border thickness", 1f, 20f, 4f, "", true), new Knob("Light intensity", 0f, 10f, 3f, "", true) },
            new[] { new Knob("Texture", new[] { "Canvas", "Brick", "Burlap", "Sandstone" }), new Knob("Scaling", 50f, 200f, 100f, "%", true), new Knob("Relief", 0f, 50f, 4f, "", true),
                    new Knob("Light", new[] { "Top left", "Top", "Top right", "Right", "Bottom right", "Bottom", "Bottom left", "Left" }, 1) },
            new[] { new Knob("Edge width", 1f, 14f, 2f, "", true), new Knob("Edge brightness", 0f, 50f, 38f, "", true), new Knob("Smoothness", 1f, 15f, 5f, "", true) },
            new[] { new Knob("Direction balance", 0f, 100f, 50f, "", true), new Knob("Stroke length", 3f, 50f, 15f, "", true), new Knob("Sharpness", 0f, 10f, 3f, "", true) },
            new[] { new Knob("Stroke length", 3f, 50f, 9f, "", true), new Knob("Sharpness", 0f, 20f, 6f, "", true), new Knob("Strength", 1f, 3f, 1f, "", true) },
            new[] { new Knob("Balance", 0f, 10f, 5f, "", true), new Knob("Black intensity", 0f, 10f, 6f, "", true), new Knob("White intensity", 0f, 10f, 2f, "", true) },
            new[] { new Knob("Stroke length", 1f, 50f, 4f, "", true), new Knob("Dark intensity", 0f, 50f, 20f, "", true), new Knob("Light intensity", 0f, 50f, 10f, "", true) },
            new[] { new Knob("Spray radius", 0f, 25f, 10f, "", true), new Knob("Smoothness", 1f, 15f, 5f, "", true) },
            new[] { new Knob("Stroke length", 0f, 20f, 12f, "", true), new Knob("Spray radius", 0f, 25f, 7f, "", true),
                    new Knob("Stroke direction", new[] { "Right diagonal", "Horizontal", "Left diagonal", "Vertical" }) },
            new[] { new Knob("Stroke width", 3f, 15f, 10f, "", true), new Knob("Stroke pressure", 0f, 15f, 2f, "", true), new Knob("Contrast", 0f, 40f, 16f, "", true) },
            new[] { new Knob("Pencil width", 1f, 24f, 4f, "", true), new Knob("Stroke pressure", 0f, 15f, 8f, "", true), new Knob("Paper brightness", 0f, 50f, 25f, "", true) },
            new[] { new Knob("Number of levels", 2f, 8f, 4f, "", true), new Knob("Edge simplicity", 0f, 10f, 4f, "", true), new Knob("Edge fidelity", 1f, 3f, 2f, "", true) },
            new[] { new Knob("Brush size", 0f, 10f, 2f, "", true), new Knob("Brush detail", 0f, 10f, 8f, "", true), new Knob("Texture", 1f, 3f, 1f, "", true) },
            new[] { new Knob("Grain", 0f, 20f, 4f, "", true), new Knob("Highlight area", 0f, 20f, 0f, "", true), new Knob("Intensity", 0f, 10f, 10f, "", true) },
            new[] { new Knob("Brush size", 0f, 10f, 2f, "", true), new Knob("Brush detail", 0f, 10f, 8f, "", true), new Knob("Texture", 1f, 3f, 1f, "", true) },
            new[] { new Knob("Glow size", -24f, 24f, 5f, "", true), new Knob("Glow brightness", 0f, 50f, 15f, "", true),
                    new Knob("Glow colour", new[] { "Blue", "Purple", "Pink", "Red", "Orange", "Yellow", "Green", "Cyan", "White" }) },
            new[] { new Knob("Brush size", 1f, 50f, 8f, "", true), new Knob("Sharpness", 0f, 40f, 7f, "", true),
                    new Knob("Brush type", new[] { "Simple", "Light rough", "Dark rough", "Wide sharp", "Wide blurry", "Sparkle" }) },
            new[] { new Knob("Stroke size", 1f, 50f, 25f, "", true), new Knob("Stroke detail", 1f, 3f, 3f, "", true), new Knob("Softness", 0f, 10f, 0f, "", true) },
        };
        public static readonly string[] Toggles = { null, "Colourize", null, null, null, null, null, null, null, "The same in red, green and blue", null, null, null, "The other way round", "Keep its lightness",
            null, null, "Down, not across", null, "Only where it is painted", "The other way round (unwrapped)", "Zoom, not spin", null, "Wrapped round",
            "On lightness alone (the colours kept)", null, "Darker, as a real glass (lightness not kept)", "Grey (all three as red)",
            null, "Stretched (the level made white)", null, null, "Each of red, green and blue alone", "Square, not round",
            "Square, not round", "Black dots alone", "Only where it is painted", "Absolute (not a share of the ink there)", null, null, null,
            "Wrapped round", null, null, null, null, "Clear between the dots", "In black and white", null, null, null, "Those the edges cut left flat", "No lighting (the strokes' colours alone)",
            "Only where it is painted", "Only where it is painted", "Lit in the brush's colour (not white)", null, null, "Grey (the lightness alone)",
            "By its lightness, both ways", null, "Inverted", null,
            null, null, null, null, null, "Inverted",
            null, null, null, null, null, null, null, null,
            null, null, null, null, null, null, null, null };

        /// <summary>Each way's settings as they were last left.</summary>
        public static readonly float[][] values = Starts();
        public static readonly bool[] toggled = new bool[Names.Length];
        public static float amount = 1f;

        static float[][] Starts()
        {
            var v = new float[Knobs.Length][];
            for (int i = 0; i < Knobs.Length; i++)
            {
                v[i] = new float[Knobs[i].Length];
                for (int k = 0; k < v[i].Length; k++) v[i][k] = Knobs[i][k].start;
            }
            return v;
        }

        public static void Reset(Way w)
        {
            for (int k = 0; k < Knobs[(int)w].Length; k++) values[(int)w][k] = Knobs[(int)w][k].start;
            toggled[(int)w] = false;
            amount = 1f;
        }

        /// <summary>New points (w by h, the top row first) from `px`, changed in this way, as much as they are selected (`within`,
        /// one for each point, or null for all) and by `fade` (0 to 1). The gradient map's colours `ramp` (null: the brush's two).</summary>
        public static Color32[] Apply(Way way, float[] v, bool on, Color32[] px, int w, int h, float[] within, float fade, int seed, Ramp ramp = null,
            Color32[] map = null, int mw = 0, int mh = 0)
        {
            var made = new Color32[px.Length];
            switch (way)
            {
                case Way.Brightness:
                case Way.Levels:
                case Way.Invert:
                case Way.Posterize:
                    EachColour(px, made, Channel(way, v));
                    break;
                case Way.Hue: Hue(px, made, v[0], v[1] / 100f, v[2] / 100f, on); break;
                case Way.Grey:
                    for (int i = 0; i < px.Length; i++)
                    {
                        byte l = (byte)Mathf.RoundToInt(Luma(px[i]) * 255f);
                        made[i] = new Color32(l, l, l, px[i].a);
                    }
                    break;
                case Way.Threshold:
                {
                    float t = v[0] / 255f;
                    for (int i = 0; i < px.Length; i++)
                    {
                        byte l = Luma(px[i]) >= t ? (byte)255 : (byte)0;
                        made[i] = new Color32(l, l, l, px[i].a);
                    }
                    break;
                }
                case Way.Blur:
                {
                    float[] p = Premultiplied(px);
                    Gauss(p, w, h, v[0]);
                    Straight(p, made);
                    break;
                }
                case Way.Sharpen: Sharpen(px, made, w, h, v[0] / 100f, v[1], v.Length > 2 ? v[2] : 0f); break;
                case Way.Noise:
                {
                    var r = new System.Random(seed);
                    float a = v[0] / 100f;
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color32 c = px[i];
                        // (the sum of two throws: more near nothing than near the most)
                        float n0 = (float)(r.NextDouble() + r.NextDouble() - 1.0) * a;
                        float n1 = on ? n0 : (float)(r.NextDouble() + r.NextDouble() - 1.0) * a;
                        float n2 = on ? n0 : (float)(r.NextDouble() + r.NextDouble() - 1.0) * a;
                        made[i] = new Color32(Byte(c.r / 255f + n0), Byte(c.g / 255f + n1), Byte(c.b / 255f + n2), c.a);
                    }
                    break;
                }
                case Way.Pixelate: Pixelate(px, made, w, h, Math.Max(1, (int)v[0])); break;
                case Way.Edges: Edges(px, made, w, h); break;
                case Way.Emboss: Emboss(px, made, w, h, v[0], (int)v[1], v[2] / 100f); break;
                case Way.Balance:
                {
                    // (each colour moved by as much as it is a middle tone: none at black or white, the most at middle grey)
                    float cr = v[0] / 100f, mg = v[1] / 100f, yb = v[2] / 100f;
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color32 p = px[i];
                        float r = p.r / 255f, g = p.g / 255f, b = p.b / 255f;
                        BalanceOf(ref r, ref g, ref b, cr, mg, yb, on);
                        made[i] = new Color32(Byte(r), Byte(g), Byte(b), p.a);
                    }
                    break;
                }
                case Way.Motion: Motion(px, made, w, h, v[0], Math.Max(1, (int)Math.Round(v[1]))); break;
                case Way.Twirl:
                {
                    // (turned by the angle at the middle, by less further out, and not at all at the edge of the round)
                    float cx = w * 0.5f, cy = h * 0.5f, radius = Math.Max(1f, Math.Min(w, h) * 0.5f * v[1] / 100f), most = v[0] * Mathf.Deg2Rad;
                    Warp(px, made, w, h, (x, y) =>
                    {
                        float dx = x - cx, dy = y - cy, d = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (d >= radius) return new Vector2(x, y);
                        float t = -most * (1f - d / radius), cos = (float)Math.Cos(t), sin = (float)Math.Sin(t);
                        return new Vector2(cx + dx * cos - dy * sin, cy + dx * sin + dy * cos);
                    });
                    break;
                }
                case Way.Wave:
                {
                    float apart = Math.Max(2f, v[0]), height = v[1], shade = v[2] / 100f, k = 2f * Mathf.PI / apart;
                    if (on) Warp(px, made, w, h, (x, y) => new Vector2(x + height * (float)Math.Sin(y * k), y));
                    else Warp(px, made, w, h, (x, y) => new Vector2(x, y + height * (float)Math.Sin(x * k)));
                    if (shade > 0f && height > 0f)
                        for (int y = 0; y < h; y++)
                            for (int x = 0; x < w; x++)
                            {
                                // (lighter where the cloth faces up to the light, darker where it turns away: the wave's slope)
                                float slope = (float)Math.Cos((on ? y + 0.5f : x + 0.5f) * k) * Math.Min(1f, height * k);
                                float f = 1f - slope * shade * 0.5f;
                                int i = y * w + x;
                                Color32 c = made[i];
                                made[i] = new Color32(Byte(c.r / 255f * f), Byte(c.g / 255f * f), Byte(c.b / 255f * f), c.a);
                            }
                    break;
                }
                case Way.Pinch:
                {
                    // (within the round: each point from nearer the middle (swelled) or further from it (pinched), by a power of how far
                    // out it is, the edge of the round kept where it is; at the layer's edges, its edge's own points, so that nothing
                    // clear comes in where the round meets them)
                    float cx = w * 0.5f, cy = h * 0.5f, radius = Math.Max(1f, Math.Min(w, h) * 0.5f * v[1] / 100f);
                    float power = (float)Math.Pow(2.0, v[0] / 100.0);
                    Warp(px, made, w, h, (x, y) =>
                    {
                        float dx = x - cx, dy = y - cy, d = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (d >= radius || d < 1e-4f) return new Vector2(x, y);
                        float r = d / radius, s = (float)Math.Pow(r, power) / r;
                        return new Vector2(Mathf.Clamp(cx + dx * s, 0.5f, w - 0.5f), Mathf.Clamp(cy + dy * s, 0.5f, h - 0.5f));
                    });
                    break;
                }
                case Way.Clouds:
                {
                    float size = Math.Max(2f, v[0]);
                    int detail = Mathf.Clamp((int)v[1], 1, 8);
                    Color a = Strokes.ink, b = Strokes.ink2;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            Color c = Color.Lerp(a, b, CloudAt(x, y, size, detail, seed));
                            int i = y * w + x;
                            made[i] = new Color32(Byte(c.r), Byte(c.g), Byte(c.b), on ? px[i].a : (byte)255);
                        }
                    break;
                }
                case Way.Polar:
                {
                    // (the top row at the middle and the bottom row at the corners; the left and right edges meeting straight up)
                    float cx = w * 0.5f, cy = h * 0.5f, most = (float)Math.Sqrt(cx * cx + cy * cy);
                    if (!on)
                        Warp(px, made, w, h, (x, y) =>
                        {
                            float dx = x - cx, dy = y - cy;
                            float t = (float)(Math.Atan2(dx, -dy) / (2.0 * Math.PI));
                            if (t < 0f) t += 1f;
                            float d = (float)Math.Sqrt(dx * dx + dy * dy) / most;
                            // (kept a half point inside the edges, so that no clear seam shows straight up or at the corners)
                            return new Vector2(Mathf.Clamp(t * w, 0.5f, w - 0.5f), Mathf.Clamp(d * h, 0.5f, h - 0.5f));
                        });
                    else
                        Warp(px, made, w, h, (x, y) =>
                        {
                            double t = x / w * 2.0 * Math.PI, d = y / h * most;
                            return new Vector2(cx + (float)(Math.Sin(t) * d), cy - (float)(Math.Cos(t) * d));
                        });
                    break;
                }
                case Way.Radial: Radial(px, made, w, h, v[0] / 100f, on); break;
                case Way.Crystallize: Crystals(px, made, w, h, Math.Max(2, (int)v[0]), seed); break;
                case Way.Offset:
                {
                    int ax = (int)Math.Round(v[0]), dn = (int)Math.Round(v[1]);
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int sx = x - ax, sy = y - dn;
                            if (on) { sx = ((sx % w) + w) % w; sy = ((sy % h) + h) % h; }
                            else if (sx < 0 || sy < 0 || sx >= w || sy >= h) continue;
                            made[y * w + x] = px[sy * w + sx];
                        }
                    break;
                }
                case Way.Curves:
                case Way.Vibrance:
                case Way.Photo:
                case Way.Mixer:
                case Way.Exposure:
                case Way.Solarize:
                case Way.Selective:
                {
                    // (as the adjustment layer changes them: one code for both)
                    Change change = Point(way, v, on, Strokes.ink, Strokes.ink2);
                    if (way == Way.Exposure || way == Way.Solarize)
                    {
                        // (each of red, green and blue changed alone: worked out once for each of the 256 values, not at each point,
                        // so that the preview keeps up with the slider)
                        var to = new byte[256];
                        for (int x = 0; x < 256; x++) { float a = x / 255f, b = a, c = a; change(ref a, ref b, ref c); to[x] = Byte(a); }
                        for (int i = 0; i < px.Length; i++) made[i] = new Color32(to[px[i].r], to[px[i].g], to[px[i].b], px[i].a);
                        break;
                    }
                    for (int i = 0; i < px.Length; i++)
                    {
                        float r = px[i].r / 255f, g = px[i].g / 255f, b = px[i].b / 255f;
                        change(ref r, ref g, ref b);
                        made[i] = new Color32(Byte(r), Byte(g), Byte(b), px[i].a);
                    }
                    break;
                }
                case Way.Shadows: ShadowsHighlights(px, made, w, h, v[0] / 100f, v[1] / 100f, v[2]); break;
                case Way.Median: Median(px, made, w, h, (int)Math.Round(v[0]), (int)Math.Round(v[1])); break;
                case Way.Equalize: Equalize(px, made, within, on); break;
                case Way.Maximum: Extreme(px, made, w, h, (int)Math.Round(v[0]), true, on); break;
                case Way.Minimum: Extreme(px, made, w, h, (int)Math.Round(v[0]), false, on); break;
                case Way.Halftone: Halftone(px, made, w, h, v[0], v[1], on); break;
                case Way.Flare: Flare(px, made, w, h, v, on); break;
                case Way.Wind: Wind(px, made, w, h, (int)Math.Round(v[0]), v[1] >= 0.5f, seed); break;
                case Way.Diffuse: Diffuse(px, made, w, h, (int)Math.Round(v[0]), Math.Max(1, (int)Math.Round(v[1])), seed); break;
                case Way.Tiles: Tiles(px, made, w, h, Math.Max(1, (int)Math.Round(v[0])), v[1] / 100f, (int)Math.Round(v[2]), seed); break;
                case Way.Contour: Contour(px, made, w, h, v[0], v[1] >= 0.5f); break;
                case Way.Pointillize: Pointillize(px, made, w, h, Math.Max(3, (int)Math.Round(v[0])), on, seed); break;
                case Way.Mezzotint: Mezzotint(px, made, w, h, Mathf.Clamp((int)Math.Round(v[0]), 0, 9), on, seed); break;
                case Way.Fragment: Fragment(px, made, w, h, Math.Max(2, (int)Math.Round(v[0])), v[1], v[2]); break;
                case Way.Facet: Facet(px, made, w, h, Math.Max(1, (int)Math.Round(v[0]))); break;
                case Way.Glowing: Glowing(px, made, w, h, Math.Max(1, (int)Math.Round(v[0])), v[1], Math.Max(1, (int)Math.Round(v[2]))); break;
                case Way.Extrude:
                    Extrude(px, made, w, h, v[0] >= 0.5f, Math.Max(2, (int)Math.Round(v[1])), Math.Max(1f, v[2]), v[3] >= 0.5f, v[4] >= 0.5f, on, seed);
                    break;
                case Way.OilPaint: OilPaint(px, made, w, h, v[0], v[1], v[2], v[3], v[4], v[5], on, seed); break;
                case Way.DiffClouds: DiffClouds(px, made, w, h, Math.Max(2f, v[0]), Mathf.Clamp((int)v[1], 1, 8), on, seed); break;
                case Way.Fibers: Fibers(px, made, w, h, Mathf.Clamp(v[0], 1f, 64f), Mathf.Clamp(v[1], 1f, 64f), on, seed); break;
                case Way.Lighting: Lighting(px, made, w, h, v, on); break;
                case Way.BoxBlur:
                {
                    // (one box, as wide as twice the radius and a point, across and then down: each point the mean of the
                    // square round it, those past the layer's edge as the edge is)
                    float[] p = Premultiplied(px), tmp = new float[p.Length];
                    int r = Mathf.Clamp((int)Math.Round(v[0]), 1, 64);
                    BoxAcross(p, tmp, w, h, r);
                    BoxDown(tmp, p, w, h, r);
                    Straight(p, made);
                    break;
                }
                case Way.SurfaceBlur: SurfaceBlur(px, made, w, h, Mathf.Clamp((int)Math.Round(v[0]), 1, 32), Mathf.Clamp(v[1], 2f, 255f)); break;
                case Way.HighPass: HighPass(px, made, w, h, Mathf.Max(0.5f, v[0]), on); break;
                case Way.Displace: Displace(px, made, w, h, v, on, seed, map, mw, mh); break;
                case Way.OceanRipple: OceanRipple(px, made, w, h, Mathf.Clamp(v[0], 1f, 15f), Mathf.Clamp(v[1], 0f, 20f), seed); break;
                case Way.Glass: Glass(px, made, w, h, Mathf.Clamp(v[0], 0f, 20f), Mathf.Clamp(v[1], 1f, 15f), Mathf.Clamp((int)Math.Round(v[2]), 0, 3), v[3], on, seed); break;
                case Way.DiffuseGlow: DiffuseGlow(px, made, w, h, v[0], v[1], v[2], seed); break;
                case Way.Craquelure: Craquelure(px, made, w, h, Mathf.Clamp(v[0], 2f, 100f), Mathf.Clamp(v[1], 0f, 10f), Mathf.Clamp(v[2], 0f, 10f), seed); break;
                case Way.Grain: Grain(px, made, w, h, Mathf.Clamp(v[0], 0f, 100f), Mathf.Clamp(v[1], 0f, 100f), Mathf.Clamp((int)Math.Round(v[2]), 0, 9), seed); break;
                case Way.MosaicTiles: MosaicTiles(px, made, w, h, Mathf.Clamp(v[0], 2f, 100f), Mathf.Clamp(v[1], 1f, 15f), Mathf.Clamp(v[2], 0f, 10f), seed); break;
                case Way.Patchwork: Patchwork(px, made, w, h, Mathf.Clamp(v[0], 0f, 10f), Mathf.Clamp(v[1], 0f, 25f), seed); break;
                case Way.StainedGlass: StainedGlass(px, made, w, h, Mathf.Clamp(v[0], 2f, 50f), Mathf.Clamp(v[1], 1f, 20f), Mathf.Clamp(v[2], 0f, 10f), seed); break;
                case Way.Texturizer: Texturizer(px, made, w, h, Mathf.Clamp((int)Math.Round(v[0]), 0, 3), Mathf.Clamp(v[1], 50f, 200f), Mathf.Clamp(v[2], 0f, 50f),
                    Mathf.Clamp((int)Math.Round(v[3]), 0, 7), on, seed); break;
                case Way.AccentedEdges: AccentedEdges(px, made, w, h, Mathf.Clamp(v[0], 1f, 14f), Mathf.Clamp(v[1], 0f, 50f), Mathf.Clamp(v[2], 1f, 15f)); break;
                case Way.AngledStrokes: AngledStrokes(px, made, w, h, Mathf.Clamp(v[0], 0f, 100f), Mathf.Clamp(v[1], 3f, 50f), Mathf.Clamp(v[2], 0f, 10f), seed); break;
                case Way.Crosshatch: Crosshatch(px, made, w, h, Mathf.Clamp(v[0], 3f, 50f), Mathf.Clamp(v[1], 0f, 20f), Mathf.Clamp((int)Math.Round(v[2]), 1, 3), seed); break;
                case Way.DarkStrokes: DarkStrokes(px, made, w, h, Mathf.Clamp(v[0], 0f, 10f), Mathf.Clamp(v[1], 0f, 10f), Mathf.Clamp(v[2], 0f, 10f), seed); break;
                case Way.InkOutlines: InkOutlines(px, made, w, h, Mathf.Clamp(v[0], 1f, 50f), Mathf.Clamp(v[1], 0f, 50f), Mathf.Clamp(v[2], 0f, 50f), seed); break;
                case Way.Spatter: Spatter(px, made, w, h, Mathf.Clamp(v[0], 0f, 25f), Mathf.Clamp(v[1], 1f, 15f), seed); break;
                case Way.SprayedStrokes: SprayedStrokes(px, made, w, h, Mathf.Clamp(v[0], 0f, 20f), Mathf.Clamp(v[1], 0f, 25f), Mathf.Clamp((int)Math.Round(v[2]), 0, 3), seed); break;
                case Way.SumiE: SumiE(px, made, w, h, Mathf.Clamp(v[0], 3f, 15f), Mathf.Clamp(v[1], 0f, 15f), Mathf.Clamp(v[2], 0f, 40f), seed); break;
                case Way.ColoredPencil: ColoredPencil(px, made, w, h, Mathf.Clamp(v[0], 1f, 24f), Mathf.Clamp(v[1], 0f, 15f), Mathf.Clamp(v[2], 0f, 50f), seed); break;
                case Way.Cutout: Cutout(px, made, w, h, Mathf.Clamp((int)Math.Round(v[0]), 2, 8), Mathf.Clamp(v[1], 0f, 10f), Mathf.Clamp((int)Math.Round(v[2]), 1, 3)); break;
                case Way.DryBrush: DryBrush(px, made, w, h, Mathf.Clamp(v[0], 0f, 10f), Mathf.Clamp(v[1], 0f, 10f), Mathf.Clamp((int)Math.Round(v[2]), 1, 3), seed); break;
                case Way.FilmGrain: FilmGrain(px, made, w, h, Mathf.Clamp(v[0], 0f, 20f), Mathf.Clamp(v[1], 0f, 20f), Mathf.Clamp(v[2], 0f, 10f), seed); break;
                case Way.Fresco: Fresco(px, made, w, h, Mathf.Clamp(v[0], 0f, 10f), Mathf.Clamp(v[1], 0f, 10f), Mathf.Clamp((int)Math.Round(v[2]), 1, 3), seed); break;
                case Way.NeonGlow: NeonGlow(px, made, w, h, Mathf.Clamp(v[0], -24f, 24f), Mathf.Clamp(v[1], 0f, 50f), Mathf.Clamp((int)Math.Round(v[2]), 0, 8)); break;
                case Way.PaintDaubs: PaintDaubs(px, made, w, h, Mathf.Clamp(v[0], 1f, 50f), Mathf.Clamp(v[1], 0f, 40f), Mathf.Clamp((int)Math.Round(v[2]), 0, 5), seed); break;
                case Way.PaletteKnife: PaletteKnife(px, made, w, h, Mathf.Clamp(v[0], 1f, 50f), Mathf.Clamp((int)Math.Round(v[1]), 1, 3), Mathf.Clamp(v[2], 0f, 10f), seed); break;
                case Way.Spherize:
                {
                    // (within the oval the layer fills, or across only or down only: each point from nearer the middle (a ball's face
                    // toward you, the middle swelled) or further from it (a bowl), the oval's edge kept where it is; at the layer's
                    // edges, its edge's own points, so that a bowl lets nothing clear in where the oval meets them)
                    float sa = Mathf.Clamp(v[0] / 100f, -1f, 1f), scx = w * 0.5f, scy = h * 0.5f;
                    int sway = Mathf.Clamp((int)Math.Round(v[1]), 0, 2);
                    Warp(px, made, w, h, (x, y) =>
                    {
                        float u = (x - scx) / scx, t = (y - scy) / scy;
                        if (sway == 1) return new Vector2(Mathf.Clamp(scx + scx * Sphered(u, sa), 0.5f, w - 0.5f), y);
                        if (sway == 2) return new Vector2(x, Mathf.Clamp(scy + scy * Sphered(t, sa), 0.5f, h - 0.5f));
                        float r = (float)Math.Sqrt(u * u + t * t);
                        if (r >= 1f || r < 1e-5f) return new Vector2(x, y);
                        float s = Sphered(r, sa) / r;
                        return new Vector2(Mathf.Clamp(scx + (x - scx) * s, 0.5f, w - 0.5f), Mathf.Clamp(scy + (y - scy) * s, 0.5f, h - 0.5f));
                    });
                    break;
                }
                case Way.Ripple:
                {
                    // (small waves both ways, as water's face: each point moved across by waves down the layer and down by waves across
                    // it, two of each, the second longer, so that the pattern does not look ruled; at the layer's edges, its edge's own
                    // points, so that nothing clear comes in)
                    float apart = v[1] < 0.5f ? 8f : v[1] < 1.5f ? 16f : 32f, high = v[0] / 100f * apart / 6f, rk = 2f * Mathf.PI / apart;
                    Warp(px, made, w, h, (x, y) => new Vector2(
                        Mathf.Clamp(x + high * (float)(Math.Sin(y * rk) + 0.5 * Math.Sin(y * rk / 1.73 + 1.3)) / 1.5f, 0.5f, w - 0.5f),
                        Mathf.Clamp(y + high * (float)(Math.Sin(x * rk) + 0.5 * Math.Sin(x * rk / 1.73 + 2.1)) / 1.5f, 0.5f, h - 0.5f)));
                    break;
                }
                case Way.ZigZag:
                {
                    // (rings from the middle, as a stone thrown into a pond makes, within the round the layer's height fills: each point
                    // moved out and in, round and back, or both, by waves of as many ridges between the middle and the round's edge,
                    // less toward the edge and none beyond it)
                    float za = v[0] / 100f, zcx = w * 0.5f, zcy = h * 0.5f, zr = Math.Max(1f, Math.Min(w, h) * 0.5f);
                    int ridges = Math.Max(1, (int)Math.Round(v[1])), zway = Mathf.Clamp((int)Math.Round(v[2]), 0, 2);
                    float zk = 2f * Mathf.PI * ridges / zr, outMost = za * zr / (4f * ridges), roundMost = za * Mathf.PI / (4f * ridges);
                    Warp(px, made, w, h, (x, y) =>
                    {
                        float dx = x - zcx, dy = y - zcy, d = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (d >= zr || d < 1e-4f) return new Vector2(x, y);
                        float wave = (float)Math.Sin(d * zk) * (1f - d / zr);
                        float outBy = zway != 2 ? outMost * wave : 0f, turn = zway != 1 ? roundMost * wave : 0f;
                        float s = (d + outBy) / d, cos = (float)Math.Cos(turn) * s, sin = (float)Math.Sin(turn) * s;
                        return new Vector2(zcx + dx * cos - dy * sin, zcy + dx * sin + dy * cos);
                    });
                    break;
                }
                case Way.Shear:
                {
                    // (each row moved across by as much as the curve is out at it: through the top's amount, the middle's and the
                    // foot's, the one smooth bow through all three; between the two nearest points; what comes in at a side the edge's
                    // own points again, or wrapped round from the other side)
                    float top = v[0], middle = v[1], foot = v[2];
                    float[] sp = Premultiplied(px);
                    var so = new float[sp.Length];
                    for (int y = 0; y < h; y++)
                    {
                        float t = (y + 0.5f) / h;
                        float by = top * 2f * (t - 0.5f) * (t - 1f) - middle * 4f * t * (t - 1f) + foot * 2f * t * (t - 0.5f);
                        for (int x = 0; x < w; x++)
                        {
                            float sx = x - by;
                            int xa = (int)Math.Floor(sx), xb = xa + 1;
                            float f = sx - xa;
                            if (on) { xa = ((xa % w) + w) % w; xb = ((xb % w) + w) % w; }
                            else { xa = Mathf.Clamp(xa, 0, w - 1); xb = Mathf.Clamp(xb, 0, w - 1); }
                            int i = (y * w + x) * 4, ja = (y * w + xa) * 4, jb = (y * w + xb) * 4;
                            for (int c = 0; c < 4; c++) so[i + c] = sp[ja + c] * (1f - f) + sp[jb + c] * f;
                        }
                    }
                    Straight(so, made);
                    break;
                }
                case Way.Map:
                {
                    // (each point the gradient's colour as far along it as the point is light: dark to light, or turned about)
                    Color[] table = (ramp ?? Ramp.Preset(0, Strokes.ink, Strokes.ink2)).Table(256);
                    for (int i = 0; i < px.Length; i++)
                    {
                        int at = Mathf.Clamp((int)(Luma(px[i]) * 255f + 0.5f), 0, 255);
                        Color c = table[on ? 255 - at : at];
                        made[i] = new Color32(Byte(c.r), Byte(c.g), Byte(c.b), px[i].a);
                    }
                    break;
                }
            }
            // (as much as selected, and by the amount: the old and the new mixed, their colours weighed by how much is seen of them)
            if (within != null || fade < 0.999f)
                for (int i = 0; i < made.Length; i++)
                {
                    float k = Mathf.Clamp01(fade) * (within != null ? within[i] : 1f);
                    if (k >= 0.999f) continue;
                    made[i] = k <= 0.001f ? px[i] : Mix(px[i], made[i], k);
                }
            return made;
        }

        static byte Byte(float x) => (byte)Mathf.RoundToInt(Mathf.Clamp01(x) * 255f);

        /// <summary>A part of a colour (0 to 1, as shown) as light (linear), and back: sRGB's own sums.</summary>
        static float Linear(float x) => x <= 0.04045f ? x / 12.92f : (float)Math.Pow((x + 0.055f) / 1.055f, 2.4);
        static float Shown(float y) => y <= 0.0031308f ? y * 12.92f : 1.055f * (float)Math.Pow(y, 1.0 / 2.4) - 0.055f;

        /// <summary>Exposure, as a camera's: the light (linear) times two to the stops, the offset added to it, and the tone it is
        /// shown at raised to one over the gamma.</summary>
        static float Expose(float x, float gain, float offset, float inv)
        {
            float y = Math.Max(0f, Linear(Mathf.Clamp01(x)) * gain + offset);
            float s = y >= 1f ? 1f : Shown(y);
            return inv == 1f ? s : (float)Math.Pow(s, inv);
        }

        /// <summary>Solarized: as it was up to the level and turned back beyond it, to black at white; stretched, the level made
        /// white and the rest in proportion.</summary>
        static float Solar(float x, float t, bool whole)
        {
            x = Mathf.Clamp01(x);
            if (x <= t) return whole ? x / t : x;
            return whole ? (1f - x) / (1f - t) : t * (1f - x) / (1f - t);
        }

        /// <summary>A colour made as light as `to` (its lightness now `l`), its hue and strength kept as far as they can be: scaled,
        /// and where that would pass white, mixed toward white instead (black made the grey of `to`).</summary>
        static void Relight(ref float r, ref float g, ref float b, float l, float to)
        {
            if (l <= 1e-5f) { r = g = b = Mathf.Clamp01(to); return; }
            float k = Math.Max(0f, to) / l;
            r *= k; g *= k; b *= k;
            if (r <= 1f && g <= 1f && b <= 1f) return;
            r = Math.Min(r, 1f); g = Math.Min(g, 1f); b = Math.Min(b, 1f);
            float now = Luma(r, g, b);
            if (now >= 0.99999f) return;
            float t = Mathf.Clamp01((to - now) / (1f - now));
            r += (1f - r) * t; g += (1f - g) * t; b += (1f - b) * t;
        }

        /// <summary>Darks lightened where what is about them is dark, and lights darkened where it is light. What is about a point is
        /// its surroundings' lightness, blurred over the radius and weighed by how much of each is seen. The shadows' curve, 1 - (1 -
        /// l) to a power above one, lifts the darks (four times at most, so black's specks are not made colours) and keeps black and
        /// white; the highlights', l to a power above one, lowers the lights; the colour is scaled with its lightness.</summary>
        static void ShadowsHighlights(Color32[] px, Color32[] made, int w, int h, float shadows, float highlights, float radius)
        {
            int n = px.Length;
            var p = new float[n * 4];
            for (int i = 0; i < n; i++)
            {
                float a = px[i].a / 255f;
                p[i * 4] = Luma(px[i]) * a;
                p[i * 4 + 1] = a;
            }
            Gauss(p, w, h, radius);
            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                float seen = p[i * 4 + 1], about = seen > 1e-5f ? Mathf.Clamp01(p[i * 4] / seen) : 0.5f;
                float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f, l = Luma(r, g, b);
                float lift = shadows * (1f - about) * (1f - about), drop = highlights * about * about;
                float to = 1f - (float)Math.Pow(Mathf.Clamp01(1f - l), 1f + 3f * lift);
                to = (float)Math.Pow(Mathf.Clamp01(to), 1f + 3f * drop);
                Relight(ref r, ref g, ref b, l, to);
                made[i] = new Color32(Byte(r), Byte(g), Byte(b), c.a);
            }
        }

        /// <summary>Each point the middle value, of each of red, green, blue and how much is seen (premultiplied), of the points in
        /// a round of the radius about it: found by keeping a count of each value as the round moves along a row, the middle moved
        /// from the last (Huang's way). With a threshold, a point is kept as it was unless it stands out from that middle by more
        /// (dust and scratches). Or, if asked, not the middle but the rank given: that share of the way from the least up.
        /// </summary>
        static void Median(Color32[] px, Color32[] made, int w, int h, int radius, int threshold, float rank = 0.5f)
        {
            int r = Math.Max(1, radius), n = px.Length;
            var reach = new int[r + r + 1];   // (how far across the round reaches on each of its rows)
            for (int dy = -r; dy <= r; dy++) reach[dy + r] = (int)Math.Floor(Math.Sqrt((r + 0.5) * (r + 0.5) - dy * dy));
            var pre = new byte[n * 4];
            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                pre[i * 4] = (byte)((c.r * c.a + 127) / 255);
                pre[i * 4 + 1] = (byte)((c.g * c.a + 127) / 255);
                pre[i * 4 + 2] = (byte)((c.b * c.a + 127) / 255);
                pre[i * 4 + 3] = c.a;
            }
            var count = new int[1024];
            var mid = new int[4];
            var below = new int[4];   // (how many of each part are less than its middle)
            for (int y = 0; y < h; y++)
            {
                Array.Clear(count, 0, 1024);
                for (int c = 0; c < 4; c++) { mid[c] = 0; below[c] = 0; }
                int total = 0;
                for (int dy = -r; dy <= r; dy++)
                {
                    int yy = y + dy;
                    if (yy < 0 || yy >= h) continue;
                    int k = Math.Min(reach[dy + r], w - 1);
                    for (int x = 0; x <= k; x++)
                    {
                        int at = (yy * w + x) * 4;
                        for (int c = 0; c < 4; c++) count[c * 256 + pre[at + c]]++;
                        total++;
                    }
                }
                for (int x = 0; x < w; x++)
                {
                    if (x > 0)
                        for (int dy = -r; dy <= r; dy++)
                        {
                            // (moved one along: the round's left edge out of the count, its right edge into it)
                            int yy = y + dy;
                            if (yy < 0 || yy >= h) continue;
                            int k = reach[dy + r], gone = x - 1 - k, come = x + k;
                            if (gone >= 0)
                            {
                                int at = (yy * w + gone) * 4;
                                for (int c = 0; c < 4; c++) { int v = pre[at + c]; count[c * 256 + v]--; if (v < mid[c]) below[c]--; }
                                total--;
                            }
                            if (come < w)
                            {
                                int at = (yy * w + come) * 4;
                                for (int c = 0; c < 4; c++) { int v = pre[at + c]; count[c * 256 + v]++; if (v < mid[c]) below[c]++; }
                                total++;
                            }
                        }
                    int half = rank == 0.5f ? (total - 1) / 2 : Mathf.Clamp((int)Math.Round((total - 1) * rank), 0, Math.Max(0, total - 1));
                    for (int c = 0; c < 4; c++)
                    {
                        int m = mid[c], b = below[c], o = c * 256;
                        while (b > half) { m--; b -= count[o + m]; }
                        while (b + count[o + m] <= half) { b += count[o + m]; m++; }
                        mid[c] = m; below[c] = b;
                    }
                    int i = y * w + x;
                    if (threshold > 0)
                    {
                        int most = 0;
                        for (int c = 0; c < 4; c++) most = Math.Max(most, Math.Abs(pre[i * 4 + c] - mid[c]));
                        if (most <= threshold) { made[i] = px[i]; continue; }
                    }
                    int a = mid[3];
                    made[i] = a == 0 ? new Color32(0, 0, 0, 0) : new Color32((byte)Math.Min(255, (mid[0] * 255 + a / 2) / a),
                        (byte)Math.Min(255, (mid[1] * 255 + a / 2) / a), (byte)Math.Min(255, (mid[2] * 255 + a / 2) / a), (byte)a);
                }
            }
        }

        /// <summary>Each point the most (or least) of those within the radius of it, in a round or a square, each of red, green, blue
        /// and how much is seen alone, the colours weighed by how much is seen (so a clear point is no colour): what is light (or
        /// dark) spreads by the radius, and a painted part on a clear layer grows (or shrinks). Each row's runs are found once for
        /// each width the round has on its rows, three looks at a point whatever the width (van Herk's, and Gil and Werman's,
        /// way), then the rows taken together.</summary>
        static void Extreme(Color32[] px, Color32[] made, int w, int h, int radius, bool most, bool square)
        {
            int r = Math.Max(1, radius), n = px.Length;
            // (how far across it reaches on each of its rows: a round as the median's, a square the radius on all)
            var reach = new int[r + r + 1];
            for (int dy = -r; dy <= r; dy++) reach[dy + r] = square ? r : (int)Math.Floor(Math.Sqrt((r + 0.5) * (r + 0.5) - dy * dy));
            var widths = new List<int>();
            var which = new int[reach.Length];
            for (int k = 0; k < reach.Length; k++)
            {
                int at = widths.IndexOf(reach[k]);
                if (at < 0) { at = widths.Count; widths.Add(reach[k]); }
                which[k] = at;
            }
            var runs = new byte[widths.Count][];
            for (int k = 0; k < runs.Length; k++) runs[k] = new byte[n];
            var part = new byte[n];
            var outp = new byte[n * 4];
            int len = w + r + r;
            var pad = new byte[len];
            var ahead = new byte[len];
            var behind = new byte[len];
            bool opaque = true;
            for (int i = 0; i < n && opaque; i++) opaque = px[i].a == 255;
            for (int c = 0; c < 4; c++)
            {
                if (c == 3 && opaque) { for (int i = 0; i < n; i++) outp[i * 4 + 3] = 255; continue; }
                for (int i = 0; i < n; i++)
                {
                    Color32 p = px[i];
                    part[i] = c == 3 ? p.a : (byte)(((c == 0 ? p.r : c == 1 ? p.g : p.b) * p.a + 127) / 255);
                }
                for (int k = 0; k < runs.Length; k++) Runs(part, runs[k], w, h, widths[k], most, pad, ahead, behind);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int best = most ? 0 : 255;
                        for (int dy = -r; dy <= r; dy++)
                        {
                            int yy = y + dy;
                            if (yy < 0 || yy >= h) continue;
                            int v = runs[which[dy + r]][yy * w + x];
                            if (most ? v > best : v < best) best = v;
                        }
                        outp[(y * w + x) * 4 + c] = (byte)best;
                    }
            }
            for (int i = 0; i < n; i++)
            {
                int a = outp[i * 4 + 3];
                made[i] = a == 0 ? new Color32(0, 0, 0, 0) : new Color32((byte)Math.Min(255, (outp[i * 4] * 255 + a / 2) / a),
                    (byte)Math.Min(255, (outp[i * 4 + 1] * 255 + a / 2) / a), (byte)Math.Min(255, (outp[i * 4 + 2] * 255 + a / 2) / a), (byte)a);
            }
        }

        /// <summary>Each point of each row the most (or least) of those within `reach` of it along the row, those beyond its ends
        /// left out: the row cut in blocks as long as the run, each point's most from its block's start and from its block's end
        /// found once, a run's most the larger of the two where it crosses from one block to the next.</summary>
        static void Runs(byte[] from, byte[] to, int w, int h, int reach, bool most, byte[] pad, byte[] ahead, byte[] behind)
        {
            int k = reach + reach + 1, len = w + reach + reach;
            byte none = most ? (byte)0 : (byte)255;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int i = 0; i < len; i++)
                {
                    int x = i - reach;
                    pad[i] = x >= 0 && x < w ? from[row + x] : none;
                }
                for (int i = 0, b = 0; i < len; i++, b++)
                {
                    if (b == k) b = 0;
                    byte v = pad[i];
                    ahead[i] = b == 0 ? v : most ? (v > ahead[i - 1] ? v : ahead[i - 1]) : (v < ahead[i - 1] ? v : ahead[i - 1]);
                }
                for (int i = len - 1; i >= 0; i--)
                {
                    byte v = pad[i];
                    behind[i] = i == len - 1 || i % k == k - 1 ? v : most ? (v > behind[i + 1] ? v : behind[i + 1]) : (v < behind[i + 1] ? v : behind[i + 1]);
                }
                for (int x = 0; x < w; x++)
                {
                    byte a = behind[x], b = ahead[x + k - 1];
                    to[row + x] = most ? (a > b ? a : b) : (a < b ? a : b);
                }
            }
        }

        /// <summary>Printed in dots, as a newspaper is: how much cyan, magenta, yellow and black each part needs (over white, as much
        /// as is seen of it), the mean of each about each dot, and each ink in rows of dots at its own angle (black at the angle
        /// given, yellow 45 degrees on, cyan 63, magenta 117, as a printer's screens lie), each dot's share of its square as
        /// strong as its ink, a full one filling it; or black dots alone, as dark as the picture is.</summary>
        static void Halftone(Color32[] px, Color32[] made, int w, int h, float radius, float angle, bool black)
        {
            int n = px.Length;
            float cell = Math.Max(2f, 2f * radius);
            var ink = new float[n * 4];
            for (int i = 0; i < n; i++)
            {
                float a = px[i].a / 255f;
                float r = 1f - a + a * px[i].r / 255f, g = 1f - a + a * px[i].g / 255f, b = 1f - a + a * px[i].b / 255f;
                int o = i * 4;
                if (black) { ink[o + 3] = 1f - (0.299f * r + 0.587f * g + 0.114f * b); continue; }
                float k = 1f - Math.Max(r, Math.Max(g, b)), d = 1f - k;
                if (d > 1e-5f) { ink[o] = (1f - r - k) / d; ink[o + 1] = (1f - g - k) / d; ink[o + 2] = (1f - b - k) / d; }
                ink[o + 3] = k;
            }
            Gauss(ink, w, h, cell * 0.35f);
            float[] turns = { angle + 63f, angle + 117f, angle + 45f, angle };
            var cover = new float[n * 4];
            for (int j = 0; j < 4; j++)
            {
                if (black && j < 3) continue;
                double t = turns[j] * Math.PI / 180.0;
                float cos = (float)Math.Cos(t), sin = (float)Math.Sin(t);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float fx = x + 0.5f, fy = y + 0.5f;
                        float u = fx * cos + fy * sin, v = -fx * sin + fy * cos;
                        float cu = ((float)Math.Floor(u / cell) + 0.5f) * cell, cv = ((float)Math.Floor(v / cell) + 0.5f) * cell;
                        int sx = Math.Min(w - 1, Math.Max(0, (int)(cu * cos - cv * sin))), sy = Math.Min(h - 1, Math.Max(0, (int)(cu * sin + cv * cos)));
                        float strong = Mathf.Clamp01(ink[(sy * w + sx) * 4 + j]);
                        if (strong <= 0f) continue;
                        float dot = Dot(strong, cell);
                        float du = u - cu, dv = v - cv;
                        cover[(y * w + x) * 4 + j] = Mathf.Clamp01(dot + 0.5f - (float)Math.Sqrt(du * du + dv * dv)) * Mathf.Clamp01(2f * dot);
                    }
            }
            for (int i = 0; i < n; i++)
            {
                int o = i * 4;
                float k = 1f - cover[o + 3];
                float r = (1f - cover[o]) * k, g = (1f - cover[o + 1]) * k, b = (1f - cover[o + 2]) * k;
                made[i] = new Color32(Byte(r), Byte(g), Byte(b), px[i].a);
            }
        }

        /// <summary>How far out a dot reaches whose share of its square (of this side) is `strong`: as much of the square as the ink
        /// is strong while the round fits in it, then on to its corners, a full one a point past them (so that it fills the
        /// square to its corners' points).</summary>
        internal static float Dot(float strong, float cell)
        {
            const float Fits = (float)(Math.PI / 4.0);
            if (strong <= Fits) return cell * (float)Math.Sqrt(strong / Math.PI);
            float half = 0.5f * cell, full = 0.70710678f * cell + 1f;
            return half + (full - half) * (strong - Fits) / (1f - Fits);
        }

        /// <summary>Tones spread evenly: each lightness (or each of red, green and blue alone) made the share of the points that are
        /// as dark or darker, each point weighed by how much it is seen and selected; the darkest made black and the lightest white.
        /// A part all of one tone is left as it is.</summary>
        static void Equalize(Color32[] px, Color32[] made, float[] within, bool each)
        {
            int n = px.Length, parts = each ? 3 : 1;
            var count = new double[parts * 256];
            double total = 0;
            for (int i = 0; i < n; i++)
            {
                double k = px[i].a / 255.0 * (within != null ? within[i] : 1f);
                if (k <= 0) continue;
                total += k;
                if (each) { count[px[i].r] += k; count[256 + px[i].g] += k; count[512 + px[i].b] += k; }
                else count[Mathf.Clamp(Mathf.RoundToInt(Luma(px[i]) * 255f), 0, 255)] += k;
            }
            var map = new float[parts * 256];
            for (int p = 0; p < parts; p++)
            {
                double first = 0, sum = 0;
                for (int v = 0; v < 256 && first <= 0; v++) first = count[p * 256 + v];
                bool flat = total - first < 1e-9;
                for (int v = 0; v < 256; v++)
                {
                    sum += count[p * 256 + v];
                    map[p * 256 + v] = flat ? v / 255f : (float)Math.Max(0.0, Math.Min(1.0, (sum - first) / (total - first)));
                }
            }
            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                if (each) { made[i] = new Color32(Byte(map[c.r]), Byte(map[256 + c.g]), Byte(map[512 + c.b]), c.a); continue; }
                float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f, l = Luma(r, g, b);
                Relight(ref r, ref g, ref b, l, map[Mathf.Clamp(Mathf.RoundToInt(l * 255f), 0, 255)]);
                made[i] = new Color32(Byte(r), Byte(g), Byte(b), c.a);
            }
        }

        /// <summary>The ways that change red, green and blue each alone: the change of one of them, 0 to 1.</summary>
        static Func<float, float> Channel(Way way, float[] v)
        {
            switch (way)
            {
                case Way.Brightness:
                {
                    float b = v[0] / 100f * 0.5f, c = v[1] / 100f;
                    float f = c >= 0f ? 1f / Math.Max(0.01f, 1f - c) : 1f + c;
                    return x => (x - 0.5f) * f + 0.5f + b;
                }
                case Way.Levels:
                {
                    float ib = v[0] / 255f, iw = Math.Max(ib + 1f / 255f, v[1] / 255f), g = 1f / Math.Max(0.01f, v[2]), ob = v[3] / 255f, ow = v[4] / 255f;
                    return x => ob + (float)Math.Pow(Mathf.Clamp01((x - ib) / (iw - ib)), g) * (ow - ob);
                }
                case Way.Invert: return x => 1f - x;
                case Way.Posterize:
                {
                    float n = Math.Max(1f, v[0] - 1f);
                    return x => (float)Math.Round(x * n) / n;
                }
            }
            return x => x;
        }

        /// <summary>Whether a way changes each point by its own colour alone: those can be a layer of their own (an adjustment
        /// layer), changing all that is under it and changed again at any time.</summary>
        public static bool PerPoint(Way w) => w == Way.Brightness || w == Way.Hue || w == Way.Levels || w == Way.Invert || w == Way.Grey
            || w == Way.Posterize || w == Way.Threshold || w == Way.Map || w == Way.Balance || w == Way.Curves || w == Way.Vibrance || w == Way.Photo
            || w == Way.Mixer || w == Way.Exposure || w == Way.Solarize || w == Way.Selective;

        /// <summary>Red, green and blue (0 to 1, not times how much of the point is seen) changed in place.</summary>
        public delegate void Change(ref float r, ref float g, ref float b);

        /// <summary>A way that changes each point by its own colour alone, made ready for these settings, as Apply changes them
        /// (the gradient map from the first colour to the second); null for the other ways.</summary>
        public static Change Point(Way way, float[] v, bool on, Color first, Color second, Ramp ramp = null)
        {
            switch (way)
            {
                case Way.Brightness:
                case Way.Levels:
                case Way.Invert:
                case Way.Posterize:
                {
                    Func<float, float> f = Channel(way, v);
                    return (ref float r, ref float g, ref float b) => { r = Mathf.Clamp01(f(r)); g = Mathf.Clamp01(f(g)); b = Mathf.Clamp01(f(b)); };
                }
                case Way.Hue:
                {
                    float turn = v[0], sat = v[1] / 100f, light = v[2] / 100f;
                    return (ref float r, ref float g, ref float b) => HueOf(ref r, ref g, ref b, turn, sat, light, on);
                }
                case Way.Grey:
                    return (ref float r, ref float g, ref float b) => { float l = Mathf.Clamp01(Luma(r, g, b)); r = l; g = l; b = l; };
                case Way.Threshold:
                {
                    float t = v[0] / 255f;
                    return (ref float r, ref float g, ref float b) => { float l = Luma(r, g, b) >= t ? 1f : 0f; r = l; g = l; b = l; };
                }
                case Way.Selective:
                {
                    // (the nine colours' four inks, as shares of one; none moved, nothing done)
                    var selInks = new float[36];
                    bool selAny = false;
                    for (int i = 0; i < 36; i++) { selInks[i] = 1 + i < v.Length ? v[1 + i] / 100f : 0f; selAny |= selInks[i] != 0f; }
                    if (!selAny) return (ref float r, ref float g, ref float b) => { };
                    bool absolute = on;
                    return (ref float r, ref float g, ref float b) => SelectiveOf(ref r, ref g, ref b, selInks, absolute);
                }
                case Way.Map when ramp != null:
                {
                    // (an adjustment layer's own gradient of more colours)
                    Color[] table = ramp.Table();
                    return (ref float r, ref float g, ref float b) =>
                    {
                        int at = Mathf.Clamp((int)(Mathf.Clamp01(Luma(r, g, b)) * 255f + 0.5f), 0, 255);
                        Color c = table[on ? 255 - at : at];
                        r = c.r; g = c.g; b = c.b;
                    };
                }
                case Way.Map:
                {
                    Color dark = on ? second : first, light = on ? first : second;
                    return (ref float r, ref float g, ref float b) =>
                    {
                        float l = Mathf.Clamp01(Luma(r, g, b));
                        r = dark.r + (light.r - dark.r) * l; g = dark.g + (light.g - dark.g) * l; b = dark.b + (light.b - dark.b) * l;
                    };
                }
                case Way.Balance:
                {
                    float cr = v[0] / 100f, mg = v[1] / 100f, yb = v[2] / 100f;
                    return (ref float r, ref float g, ref float b) =>
                    {
                        BalanceOf(ref r, ref g, ref b, cr, mg, yb, on);
                        r = Mathf.Clamp01(r); g = Mathf.Clamp01(g); b = Mathf.Clamp01(b);
                    };
                }
                case Way.Curves:
                {
                    float[] curve = Curve(v);
                    if (!on) return (ref float r, ref float g, ref float b) => { r = Along(curve, r); g = Along(curve, g); b = Along(curve, b); };
                    // (on lightness alone: the colour moved by as much as its lightness moved, so that its hue and greyness stay)
                    return (ref float r, ref float g, ref float b) =>
                    {
                        float l = Luma(r, g, b), d = Along(curve, l) - l;
                        r = Mathf.Clamp01(r + d); g = Mathf.Clamp01(g + d); b = Mathf.Clamp01(b + d);
                    };
                }
                case Way.Vibrance:
                {
                    float vib = v[0] / 100f, sat = 1f + v[1] / 100f;
                    return (ref float r, ref float g, ref float b) =>
                    {
                        // (away from or toward its own grey, its lightness kept: the greyer it is, the more vibrance moves it)
                        float l = Luma(r, g, b), colourful = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                        float k = sat * Math.Max(0f, 1f + vib * (1f - colourful));
                        r = Mathf.Clamp01(l + (r - l) * k); g = Mathf.Clamp01(l + (g - l) * k); b = Mathf.Clamp01(l + (b - l) * k);
                    };
                }
                case Way.Photo:
                {
                    float density = v[0] / 100f;
                    Color glass = first;
                    return (ref float r, ref float g, ref float b) =>
                    {
                        float l = Luma(r, g, b);
                        float nr = r + (r * glass.r - r) * density, ng = g + (g * glass.g - g) * density, nb = b + (b * glass.b - b) * density;
                        if (!on) { float d = l - Luma(nr, ng, nb); nr += d; ng += d; nb += d; }
                        r = Mathf.Clamp01(nr); g = Mathf.Clamp01(ng); b = Mathf.Clamp01(nb);
                    };
                }
                case Way.Exposure:
                {
                    float gain = (float)Math.Pow(2.0, v[0]), offset = v[1] / 100f, inv = 1f / Math.Max(0.01f, v[2]);
                    return (ref float r, ref float g, ref float b) => { r = Expose(r, gain, offset, inv); g = Expose(g, gain, offset, inv); b = Expose(b, gain, offset, inv); };
                }
                case Way.Solarize:
                {
                    float t = Mathf.Clamp(v[0] / 255f, 1f / 255f, 254f / 255f);
                    bool whole = on;
                    return (ref float r, ref float g, ref float b) => { r = Solar(r, t, whole); g = Solar(g, t, whole); b = Solar(b, t, whole); };
                }
                case Way.Mixer:
                {
                    var m = new float[9];
                    for (int i = 0; i < 9; i++) m[i] = v[i] / 100f;
                    if (on) return (ref float r, ref float g, ref float b) => { float l = Mathf.Clamp01(m[0] * r + m[1] * g + m[2] * b); r = l; g = l; b = l; };
                    return (ref float r, ref float g, ref float b) =>
                    {
                        float nr = m[0] * r + m[1] * g + m[2] * b, ng = m[3] * r + m[4] * g + m[5] * b, nb = m[6] * r + m[7] * g + m[8] * b;
                        r = Mathf.Clamp01(nr); g = Mathf.Clamp01(ng); b = Mathf.Clamp01(nb);
                    };
                }
            }
            return null;
        }

        /// <summary>The curve through what black, a quarter, the middle, three quarters and white become (percentages), as 257
        /// heights from 0 to 1: smooth between them (Fritsch and Carlson's way, so that it never turns back between two that rise
        /// or fall), each kept from 0 to 1.</summary>
        static float[] Curve(float[] v)
        {
            float[] y = { v[0] / 100f, v[1] / 100f, v[2] / 100f, v[3] / 100f, v[4] / 100f };
            const float h = 0.25f;
            var d = new float[4];
            for (int i = 0; i < 4; i++) d[i] = (y[i + 1] - y[i]) / h;
            var m = new float[5];
            m[0] = d[0]; m[4] = d[3];
            for (int i = 1; i < 4; i++) m[i] = d[i - 1] * d[i] <= 0f ? 0f : (d[i - 1] + d[i]) / 2f;
            for (int i = 0; i < 4; i++)
            {
                if (d[i] == 0f) { m[i] = 0f; m[i + 1] = 0f; continue; }
                float a = m[i] / d[i], b = m[i + 1] / d[i], s2 = a * a + b * b;
                if (s2 > 9f) { float t = 3f / (float)Math.Sqrt(s2); m[i] = t * a * d[i]; m[i + 1] = t * b * d[i]; }
            }
            var curve = new float[257];
            for (int k = 0; k <= 256; k++)
            {
                float x = k / 256f;
                int i = Math.Min(3, (int)(x / h));
                float t = (x - i * h) / h, t2 = t * t, t3 = t2 * t;
                float yv = (2f * t3 - 3f * t2 + 1f) * y[i] + (t3 - 2f * t2 + t) * h * m[i] + (-2f * t3 + 3f * t2) * y[i + 1] + (t3 - t2) * h * m[i + 1];
                curve[k] = Mathf.Clamp01(yv);
            }
            return curve;
        }

        static float Along(float[] curve, float x)
        {
            float f = Mathf.Clamp01(x) * 256f;
            int i = Math.Min(255, (int)f);
            return curve[i] + (curve[i + 1] - curve[i]) * (f - i);
        }

        /// <summary>Each colour moved by as much as it is a middle tone (none at black or white, the most at middle grey), its
        /// lightness kept if asked.</summary>
        static void BalanceOf(ref float r, ref float g, ref float b, float cr, float mg, float yb, bool keep)
        {
            float lum = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            float mid = 2f * lum * (1f - lum);
            r = Mathf.Clamp01(r + cr * mid); g = Mathf.Clamp01(g + mg * mid); b = Mathf.Clamp01(b + yb * mid);
            if (keep)
            {
                float d = lum - (0.2126f * r + 0.7152f * g + 0.0722f * b);
                r += d; g += d; b += d;
            }
        }

        /// <summary>How light a colour looks (Rec. 709's weights), 0 to 1.</summary>
        public static float Luma(Color32 c) => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
        public static float Luma(float r, float g, float b) => 0.2126f * r + 0.7152f * g + 0.0722f * b;

        static void EachColour(Color32[] px, Color32[] made, Func<float, float> f)
        {
            // (each of the 256 values once, not each point's)
            var table = new byte[256];
            for (int i = 0; i < 256; i++) table[i] = Byte(f(i / 255f));
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                made[i] = new Color32(table[c.r], table[c.g], table[c.b], c.a);
            }
        }

        /// <summary>Whether a way's knob is shown: of the selective colour's, its four inks for the colours chosen alone; of the
        /// lighting's, those its kind of light has, and the texture's height with a texture.</summary>
        public static bool Shown(Way w, float[] v, int k)
        {
            if (w == Way.Lighting && v != null && v.Length > 12)
            {
                int kind = Mathf.Clamp((int)Math.Round(v[2]), 0, 2);
                // (where it is, for a spot or a point; its angle, for a spot or one from far away; its size, a spot's or a
                // point's; the hotspot, a spot's)
                if (k <= 1 || k == 4) return kind != 2;
                if (k == 3) return kind != 1;
                if (k == 5) return kind == 0;
                if (k == 12) return v[11] >= 0.5f;
                return true;
            }
            if (w == Way.Displace && v != null && v.Length > 5)
            {
                // (the fit only for another layer's map, the size only for the clouds')
                int map = Mathf.Clamp((int)Math.Round(v[2]), 0, 2);
                if (k == 3) return map == 2;
                if (k == 5) return map == 0;
                return true;
            }
            return w != Way.Selective || k == 0 || v == null || v.Length == 0 || (k - 1) / 4 == Mathf.Clamp((int)Math.Round(v[0]), 0, 8);
        }

        /// <summary>One of the selective colour's colours by its name ("reds", "blues"...), or -1.</summary>
        public static int SelectiveNamed(string name) => Array.FindIndex(SelectiveColours, n => n.Equals(name, StringComparison.OrdinalIgnoreCase));

        /// <summary>A colour's inks (cyan, magenta and yellow: red, green and blue taken from white) changed by how much it is each
        /// of the selective colour's nine: the reds by how far its red is above the next (the greens and blues likewise), the
        /// yellows by how far the next is above its least (the cyans and magentas likewise), the whites by how far its least is
        /// above the middle, the blacks by how far its most is below it, the neutrals by how grey and middling it is. Each ink
        /// moved by a share of what is there of it (black by a share of all three), or by as much as the amount (absolute).
        /// Made from what the inks are, not from any program's.</summary>
        static void SelectiveOf(ref float r, ref float g, ref float b, float[] inks, bool absolute)
        {
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), mid = r + g + b - max - min;
            float c = 1f - r, m = 1f - g, y = 1f - b, dc = 0f, dm = 0f, dy = 0f;
            for (int k = 0; k < 9; k++)
            {
                float part = PartOf(k, r, g, b, max, min, mid);
                if (part <= 0f) continue;
                float ic = inks[k * 4], im = inks[k * 4 + 1], iy = inks[k * 4 + 2], ik = inks[k * 4 + 3];
                if (absolute)
                {
                    dc += part * (ic + ik); dm += part * (im + ik); dy += part * (iy + ik);
                }
                else
                {
                    float all = part * ik * (c + m + y) / 3f;
                    dc += part * ic * c + all; dm += part * im * m + all; dy += part * iy * y + all;
                }
            }
            r = 1f - Mathf.Clamp01(c + dc); g = 1f - Mathf.Clamp01(m + dm); b = 1f - Mathf.Clamp01(y + dy);
        }

        /// <summary>How much a colour is the selective colour's `k`th of its nine, 0 to 1 (the reds, yellows, greens, cyans,
        /// blues, magentas, whites, neutrals and blacks in turn; see SelectiveOf). The selection by colour takes the first six
        /// so.</summary>
        public static float PartOf(int k, float r, float g, float b)
        {
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            return PartOf(k, r, g, b, max, min, r + g + b - max - min);
        }

        static float PartOf(int k, float r, float g, float b, float max, float min, float mid)
        {
            // (where two are the most or the least, the next is as far as they are: none of either)
            switch (k)
            {
                case 0: return r == max ? max - mid : 0f;
                case 1: return b == min ? mid - min : 0f;
                case 2: return g == max ? max - mid : 0f;
                case 3: return r == min ? mid - min : 0f;
                case 4: return b == max ? max - mid : 0f;
                case 5: return g == min ? mid - min : 0f;
                case 6: return Mathf.Clamp01((min - 0.5f) * 2f);
                case 7: return (1f - (max - min)) * (1f - Math.Abs(max + min - 1f));
                default: return Mathf.Clamp01((0.5f - max) * 2f);
            }
        }

        // (a lens flare's reflections: how far along the line from the light through the middle (the middle at 1, the light's
        // mirror at 2), how big (a share of the flare's size), their red, green and blue, how strong, and six-sided or round)
        static readonly float[,] Ghosts =
        {
            { 0.35f, 0.020f, 1.00f, 0.80f, 0.50f, 0.35f, 0f },
            { 0.62f, 0.050f, 0.60f, 1.00f, 0.65f, 0.16f, 1f },
            { 1.15f, 0.028f, 0.65f, 0.75f, 1.00f, 0.30f, 0f },
            { 1.42f, 0.090f, 0.50f, 0.65f, 1.00f, 0.10f, 1f },
            { 1.75f, 0.045f, 1.00f, 0.60f, 0.50f, 0.18f, 0f },
            { 2.10f, 0.150f, 0.60f, 0.90f, 1.00f, 0.07f, 1f },
            { 2.45f, 0.060f, 0.85f, 1.00f, 0.60f, 0.10f, 0f },
        };

        /// <summary>A lens flare: a bright light at a point of the picture (across and down, as shares of it) as a camera's lens
        /// sees it: a white core in a warm glow, rays about it, a faint ring whose colours lie a little apart, and along the line
        /// from it through the middle the lens's reflections of it, round or six-sided. Laid on as light (screen), so that the
        /// dark takes it most and white stays white; on clear points the light is seen by itself, unless only where it is
        /// painted. Made from how a lens flares, not from any program's.</summary>
        static void Flare(Color32[] px, Color32[] made, int w, int h, float[] v, bool onlyPainted)
        {
            float fx = v[0] / 100f * w, fy = v[1] / 100f * h, bright = Math.Max(0f, v[2] / 100f);
            float s = Math.Max(4f, v[3] / 100f * h), reflect = Mathf.Clamp01(v[4] / 100f);
            int rays = Mathf.Clamp((int)Math.Round(v[5]), 0, 24);
            float vx = w * 0.5f - fx, vy = h * 0.5f - fy;
            // (each ray as long as its own: every other one shorter, none quite like the next)
            var reach = new float[Math.Max(1, rays)];
            var throw_ = new System.Random(rays * 131 + 7);
            for (int i = 0; i < rays; i++) reach[i] = s * (i % 2 == 0 ? 0.3f : 0.17f) * (0.75f + 0.5f * (float)throw_.NextDouble());
            float core = 0.03f * s, glowNear = 0.09f * s, glowFar = 0.3f * s, rayWide = Math.Max(0.8f, 0.004f * s), rayRoot = 0.08f * s;
            float ring = 0.42f * s, ringWide = 0.025f * s;
            int n = Ghosts.GetLength(0);
            var gx = new float[n];
            var gy = new float[n];
            var gr = new float[n];
            for (int g = 0; g < n; g++) { gx[g] = fx + vx * Ghosts[g, 0]; gy[g] = fy + vy * Ghosts[g, 0]; gr[g] = Math.Max(1f, Ghosts[g, 1] * s); }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - fx, dy = y + 0.5f - fy, d2 = dx * dx + dy * dy, d = (float)Math.Sqrt(d2);
                    // (the core, white, and the glow about it, warm)
                    float c0 = 1.5f * (float)Math.Exp(-d2 / (core * core));
                    float glow = 0.6f * (float)Math.Exp(-d / glowNear) + 0.22f * (float)Math.Exp(-d / glowFar);
                    float lr = c0 + glow, lg = c0 + glow * 0.86f, lb = c0 + glow * 0.68f;
                    // (the rays: thin, wider at their roots, each fading out along its own length)
                    if (rays > 0 && d > 0.5f)
                    {
                        float at = (float)((Math.Atan2(dy, dx) + Math.PI) / (2.0 * Math.PI) * rays);
                        float nearest = (float)Math.Round(at);
                        int ri = ((int)nearest % rays + rays) % rays;
                        float across = Math.Abs(at - nearest) / rays * 2f * Mathf.PI * d;
                        float wide = rayWide * (1f + 1.5f * (float)Math.Exp(-d / rayRoot));
                        float ray = 0.45f * (float)Math.Exp(-d / reach[ri]) * (float)Math.Exp(-across * across / (wide * wide));
                        lr += ray; lg += ray * 0.95f; lb += ray * 0.9f;
                    }
                    // (the ring: each colour at its own distance, as a lens bends them apart)
                    float er = (d - ring * 1.04f) / ringWide, eg = (d - ring) / ringWide, eb = (d - ring * 0.96f) / ringWide;
                    lr += 0.035f * (float)Math.Exp(-er * er); lg += 0.035f * (float)Math.Exp(-eg * eg); lb += 0.035f * (float)Math.Exp(-eb * eb);
                    // (the reflections, along the line from the light through the middle)
                    if (reflect > 0f)
                        for (int g = 0; g < n; g++)
                        {
                            float ox = x + 0.5f - gx[g], oy = y + 0.5f - gy[g], rad = gr[g];
                            if (Math.Abs(ox) > rad * 1.3f || Math.Abs(oy) > rad * 1.3f) continue;
                            float dist = Ghosts[g, 6] > 0.5f ? Six(ox, oy) : (float)Math.Sqrt(ox * ox + oy * oy);
                            if (dist > rad * 1.25f) continue;
                            // (a disc a little brighter at its rim, its edge soft)
                            float inside = Mathf.Clamp01((rad - dist) / (0.18f * rad) + 0.5f);
                            float e = (dist - rad * 0.9f) / (0.08f * rad);
                            float k = (0.55f * inside + 0.45f * (float)Math.Exp(-e * e)) * Ghosts[g, 5] * reflect;
                            lr += k * Ghosts[g, 2]; lg += k * Ghosts[g, 3]; lb += k * Ghosts[g, 4];
                        }
                    float sr = Mathf.Clamp01(lr * bright), sg = Mathf.Clamp01(lg * bright), sb = Mathf.Clamp01(lb * bright);
                    int i = y * w + x;
                    Color32 p = px[i];
                    float cr = p.r / 255f, cg = p.g / 255f, cb = p.b / 255f;
                    if (onlyPainted)
                    {
                        // (the light on the colours alone: the clear kept clear)
                        made[i] = new Color32(Byte(cr + sr - cr * sr), Byte(cg + sg - cg * sg), Byte(cb + sb - cb * sb), p.a);
                        continue;
                    }
                    // (as a layer of light screened over it, weighed by how much is seen of each)
                    float ab = p.a / 255f, al = Math.Max(sr, Math.Max(sg, sb));
                    float ao = al + ab - al * ab;
                    if (ao <= 0.0001f) { made[i] = new Color32(0, 0, 0, 0); continue; }
                    float pr = cr * ab, pg = cg * ab, pb = cb * ab;
                    made[i] = new Color32(Byte((sr + pr - sr * pr) / ao), Byte((sg + pg - sg * pg) / ao), Byte((sb + pb - sb * pb) / ao), Byte(ao));
                }
        }

        /// <summary>How far a point is from the middle of a six-sided shape (to its flat sides), as a lens's blades make one.</summary>
        static float Six(float x, float y)
        {
            const float c = 0.8660254f;   // (the cosine of 30 degrees)
            float a = Math.Abs(y), b = Math.Abs(c * x + 0.5f * y), d = Math.Abs(c * x - 0.5f * y);
            return Math.Max(a, Math.Max(b, d));
        }

        /// <summary>Two colours mixed, k of the second, weighed by how much is seen of each.</summary>
        internal static Color32 Mix(Color32 a, Color32 b, float k)
        {
            float aa = a.a / 255f, ba = b.a / 255f;
            float al = aa + (ba - aa) * k;
            if (al <= 0.0001f) return new Color32(0, 0, 0, 0);
            float r = (a.r * aa + (b.r * ba - a.r * aa) * k) / al, g = (a.g * aa + (b.g * ba - a.g * aa) * k) / al, bl = (a.b * aa + (b.b * ba - a.b * aa) * k) / al;
            return new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(bl), 0, 255), Byte(al));
        }

        // ---- hue, saturation and lightness

        static void Hue(Color32[] px, Color32[] made, float turn, float sat, float light, bool colourize)
        {
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f;
                HueOf(ref r, ref g, ref b, turn, sat, light, colourize);
                made[i] = new Color32(Byte(r), Byte(g), Byte(b), c.a);
            }
        }

        static void HueOf(ref float r, ref float g, ref float b, float turn, float sat, float light, bool colourize)
        {
            ToHsl(r, g, b, out float h, out float s, out float l);
            if (colourize)
            {
                h = ((turn % 360f) + 360f) % 360f / 360f;
                s = Mathf.Clamp01(0.5f + sat * 0.5f);
            }
            else
            {
                h = (((h * 360f + turn) % 360f) + 360f) % 360f / 360f;
                s = Mathf.Clamp01(s * (1f + sat));
            }
            l = light >= 0f ? l + (1f - l) * light : l * (1f + light);
            FromHsl(h, s, Mathf.Clamp01(l), out r, out g, out b);
        }

        public static void ToHsl(float r, float g, float b, out float h, out float s, out float l)
        {
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            l = (max + min) * 0.5f;
            float d = max - min;
            if (d <= 1e-6f) { h = 0f; s = 0f; return; }
            s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6f : 0f);
            else if (max == g) h = (b - r) / d + 2f;
            else h = (r - g) / d + 4f;
            h /= 6f;
        }

        public static void FromHsl(float h, float s, float l, out float r, out float g, out float b)
        {
            if (s <= 1e-6f) { r = g = b = l; return; }
            float q = l < 0.5f ? l * (1f + s) : l + s - l * s, p = 2f * l - q;
            r = Part(p, q, h + 1f / 3f);
            g = Part(p, q, h);
            b = Part(p, q, h - 1f / 3f);
        }

        static float Part(float p, float q, float t)
        {
            if (t < 0f) t += 1f;
            if (t > 1f) t -= 1f;
            if (t < 1f / 6f) return p + (q - p) * 6f * t;
            if (t < 0.5f) return q;
            if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
            return p;
        }

        // ---- blurring: points weighed by how much is seen of them, so that what is clear does not darken what is beside it

        static float[] Premultiplied(Color32[] px)
        {
            var p = new float[px.Length * 4];
            for (int i = 0, o = 0; i < px.Length; i++, o += 4)
            {
                float a = px[i].a / 255f;
                p[o] = px[i].r / 255f * a; p[o + 1] = px[i].g / 255f * a; p[o + 2] = px[i].b / 255f * a; p[o + 3] = a;
            }
            return p;
        }

        /// <summary>How far out a point is taken from (0 to 1 from the middle to the edge; signed, across only or down only), seen
        /// `r` out on a ball's face toward you (the amount more than nothing: the arc to it, nearer the middle) or in a bowl (less:
        /// its sine, further out), as much of the way as the amount.</summary>
        static float Sphered(float r, float a)
        {
            float m = Math.Abs(r);
            if (m >= 1f) return r;
            float f = a >= 0f ? (float)(Math.Asin(m) * 2.0 / Math.PI) : (float)Math.Sin(m * Math.PI / 2.0);
            return Math.Sign(r) * (m + Math.Abs(a) * (f - m));
        }

        /// <summary>Wind: light blown across in thin streaks, each row's as long as a throw says (Blast longer; Stagger begun a
        /// few points downwind of where it comes from): each point mixed toward the one upwind of it in its streak that is the
        /// most lighter than it, weighed by how far along the streak, the more the nearer (light carried over dark, the light
        /// as seen: clear is dark).</summary>
        static void Wind(Color32[] px, Color32[] made, int w, int h, int strength, bool fromRight, int seed)
        {
            float[] p = Premultiplied(px);
            var light = new float[px.Length];
            for (int i = 0, o = 0; i < px.Length; i++, o += 4) light[i] = Luma(p[o], p[o + 1], p[o + 2]);
            var q = (float[])p.Clone();
            int dir = fromRight ? -1 : 1;
            for (int y = 0; y < h; y++)
            {
                float t = Thrown(y, 0, seed * 17 + 5);
                int len = strength == 1 ? 16 + (int)(t * 48f) : 4 + (int)(t * 20f);
                int apart = strength == 2 ? 1 + (int)(Thrown(y, 1, seed * 17 + 6) * 8f) : 1;
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, from = -1;
                    float best = 0f, k = 0f;
                    for (int d = apart; d < apart + len; d++)
                    {
                        int sx = x - dir * d;
                        if (sx < 0 || sx >= w) break;
                        float f = 1f - (d - apart) / (float)len, gain = (light[y * w + sx] - light[i]) * f;
                        if (gain > best) { best = gain; from = y * w + sx; k = f; }
                    }
                    if (from < 0) continue;
                    int oi = i * 4, os = from * 4;
                    for (int c = 0; c < 4; c++) q[oi + c] = p[oi + c] + (p[os + c] - p[oi + c]) * k;
                }
            }
            Straight(q, made);
        }

        /// <summary>Diffuse: each point taken from one near it, thrown at random within the spread (the same for the same
        /// throw): any (Normal), only a darker one (Darken only), only a lighter one (Lighten only), or the most like it of four
        /// (Anisotropic: moved along the layer's edges rather than across them). Lighter and darker as seen: clear is dark.</summary>
        static void Diffuse(Color32[] px, Color32[] made, int w, int h, int mode, int spread, int seed)
        {
            int side = 2 * spread + 1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, take = i;
                    float least = float.MaxValue;
                    for (int n = 0; n < (mode == 3 ? 4 : 1); n++)
                    {
                        int sx = Mathf.Clamp(x - spread + Math.Min(side - 1, (int)(Thrown(x, y, seed * 11 + 2 * n) * side)), 0, w - 1);
                        int sy = Mathf.Clamp(y - spread + Math.Min(side - 1, (int)(Thrown(x, y, seed * 11 + 2 * n + 1) * side)), 0, h - 1);
                        int j = sy * w + sx;
                        if (mode != 3) { take = j; continue; }
                        if (j == i) continue;
                        float apart = ColourApart(px[i], px[j]);
                        if (apart < least) { least = apart; take = j; }
                    }
                    Color32 was = px[i], now = px[take];
                    if ((mode == 1 && LightSeen(now) > LightSeen(was)) || (mode == 2 && LightSeen(now) < LightSeen(was))) now = was;
                    made[i] = now;
                }
        }

        static float LightSeen(Color32 c) => Luma(c) * c.a / 255f;
        static float ColourApart(Color32 a, Color32 b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) + Math.Abs(a.a - b.a);

        /// <summary>Tiles: the layer cut into square tiles, as many down the flag as set (its shorter side), each moved at random
        /// by up to the offset (a share of a tile), one after another; between them clear, the colour, the second colour, the layer
        /// turned about, or the layer as it was.</summary>
        static void Tiles(Color32[] px, Color32[] made, int w, int h, int count, float offset, int between, int seed)
        {
            Color32 under = between == 1 ? (Color32)Strokes.ink : between == 2 ? (Color32)Strokes.ink2 : new Color32(0, 0, 0, 0);
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                made[i] = between == 3 ? new Color32((byte)(255 - c.r), (byte)(255 - c.g), (byte)(255 - c.b), c.a) : between == 4 ? c : under;
            }
            float size = Math.Min(w, h) / (float)count;
            int across = (int)Math.Ceiling(w / size - 1e-4f), down = (int)Math.Ceiling(h / size - 1e-4f);
            for (int ty = 0; ty < down; ty++)
                for (int tx = 0; tx < across; tx++)
                {
                    int x0 = (int)Math.Round(tx * size), x1 = Math.Min(w, (int)Math.Round((tx + 1) * size));
                    int y0 = (int)Math.Round(ty * size), y1 = Math.Min(h, (int)Math.Round((ty + 1) * size));
                    int ox = (int)Math.Round((Thrown(tx, ty, seed * 13 + 1) * 2f - 1f) * offset * size);
                    int oy = (int)Math.Round((Thrown(tx, ty, seed * 13 + 2) * 2f - 1f) * offset * size);
                    for (int y = y0; y < y1; y++)
                    {
                        int dy = y + oy;
                        if (dy < 0 || dy >= h) continue;
                        for (int x = x0; x < x1; x++)
                        {
                            int dx = x + ox;
                            if (dx >= 0 && dx < w) made[dy * w + dx] = px[y * w + x];
                        }
                    }
                }
        }

        /// <summary>Trace contour: white, with a thin line where each of the red, green and blue crosses the level, as a contour
        /// map's: on the points under it (Lower) or over it (Upper) beside one, across or down, that is not; each colour's line
        /// dark in that colour alone, a line of all three black. Clearness kept.</summary>
        static void Contour(Color32[] px, Color32[] made, int w, int h, float level, bool upper)
        {
            var line = new byte[3];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    for (int ch = 0; ch < 3; ch++)
                    {
                        bool on = OnSide(ChannelOf(px[i], ch), level, upper) && ((x > 0 && !OnSide(ChannelOf(px[i - 1], ch), level, upper))
                            || (x < w - 1 && !OnSide(ChannelOf(px[i + 1], ch), level, upper)) || (y > 0 && !OnSide(ChannelOf(px[i - w], ch), level, upper))
                            || (y < h - 1 && !OnSide(ChannelOf(px[i + w], ch), level, upper)));
                        line[ch] = on ? (byte)0 : (byte)255;
                    }
                    made[i] = new Color32(line[0], line[1], line[2], px[i].a);
                }
        }

        static float ChannelOf(Color32 c, int ch) => ch == 0 ? c.r : ch == 1 ? c.g : c.b;
        static bool OnSide(float value, float level, bool upper) => upper ? value > level : value < level;

        /// <summary>Pointillize: dots of the layer's own colours at random places about a cell apart (one thrown within each
        /// cell of a grid), each six tenths of a cell out from its middle and soft at its edge by a point, the mean of the layer
        /// within it (weighed by how much is seen) with its red, green and blue each moved by up to a sixteenth either way, as a
        /// painter's dabs are; laid one over another in a thrown order. Under them the second colour as a canvas, as much as the
        /// layer is painted there (none where it is clear), or nothing. A dot over what is clear is not laid.</summary>
        static void Pointillize(Color32[] px, Color32[] made, int w, int h, int size, bool clear, int seed)
        {
            float[] p = Premultiplied(px);
            Color canvas = Strokes.ink2;
            var o = new float[made.Length * 4];
            if (!clear)
                for (int i = 0, k = 0; i < made.Length; i++, k += 4)
                {
                    float under = px[i].a / 255f * canvas.a;
                    o[k] = canvas.r * under; o[k + 1] = canvas.g * under; o[k + 2] = canvas.b * under; o[k + 3] = under;
                }
            int gw = w / size + 2, gh = h / size + 2;
            float radius = size * 0.6f;
            var order = new int[gw * gh];
            var when = new float[gw * gh];
            for (int j = 0; j < order.Length; j++) { order[j] = j; when[j] = Thrown(j % gw, j / gw, seed * 11 + 4); }
            Array.Sort(when, order);
            var dab = new float[4];
            foreach (int j in order)
            {
                int gx = j % gw, gy = j / gw;
                float cx = (gx + Thrown(gx, gy, seed * 11 + 1)) * size, cy = (gy + Thrown(gx, gy, seed * 11 + 2)) * size;
                int x0 = Math.Max(0, (int)Math.Floor(cx - radius - 1f)), x1 = Math.Min(w - 1, (int)Math.Ceiling(cx + radius + 1f));
                int y0 = Math.Max(0, (int)Math.Floor(cy - radius - 1f)), y1 = Math.Min(h - 1, (int)Math.Ceiling(cy + radius + 1f));
                if (x0 > x1 || y0 > y1) continue;
                float r = 0f, g = 0f, b = 0f, a = 0f;
                int n = 0;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float ddx = x + 0.5f - cx, ddy = y + 0.5f - cy;
                        if (ddx * ddx + ddy * ddy > radius * radius) continue;
                        int k = (y * w + x) * 4;
                        r += p[k]; g += p[k + 1]; b += p[k + 2]; a += p[k + 3]; n++;
                    }
                if (n == 0 || a <= 0.0001f) continue;
                float seen = a / n;
                dab[0] = Mathf.Clamp01(r / a + (Thrown(gx, gy, seed * 11 + 5) - 0.5f) / 8f) * seen;
                dab[1] = Mathf.Clamp01(g / a + (Thrown(gx, gy, seed * 11 + 6) - 0.5f) / 8f) * seen;
                dab[2] = Mathf.Clamp01(b / a + (Thrown(gx, gy, seed * 11 + 7) - 0.5f) / 8f) * seen;
                dab[3] = seen;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float ddx = x + 0.5f - cx, ddy = y + 0.5f - cy;
                        float cover = Mathf.Clamp01(radius + 0.5f - (float)Math.Sqrt(ddx * ddx + ddy * ddy));
                        if (cover <= 0f) continue;
                        int k = (y * w + x) * 4;
                        float keep = 1f - dab[3] * cover;
                        for (int c = 0; c < 4; c++) o[k + c] = dab[c] * cover + o[k + c] * keep;
                    }
            }
            Straight(o, made);
        }

        /// <summary>Mezzotint: each of red, green and blue made all or nothing (or, in black and white, the lightness), as an
        /// old engraving's tones are: on where it is stronger than a level thrown at random, so that it is on as often as it is
        /// strong. Clearness kept.</summary>
        static void Mezzotint(Color32[] px, Color32[] made, int w, int h, int kind, bool grey, int seed)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Color32 c = px[i];
                    if (grey)
                    {
                        byte l = Luma(c) * 255f > 0.5f + MezzoLevel(kind, x, y, seed) * 254f ? (byte)255 : (byte)0;
                        made[i] = new Color32(l, l, l, c.a);
                        continue;
                    }
                    made[i] = new Color32(c.r > 0.5f + MezzoLevel(kind, x, y, seed * 3 + 1) * 254f ? (byte)255 : (byte)0,
                        c.g > 0.5f + MezzoLevel(kind, x, y, seed * 3 + 2) * 254f ? (byte)255 : (byte)0,
                        c.b > 0.5f + MezzoLevel(kind, x, y, seed * 3 + 3) * 254f ? (byte)255 : (byte)0, c.a);
                }
        }

        /// <summary>The mezzotint's level at a point, 0 to 1: thrown for each point (fine dots), for squares of two (medium),
        /// smoothly over two or four points (grainy and coarse), or the same along lines across 4, 8 or 16 points long or
        /// strokes aslant (down to the right) as long, each row's or stroke's begun at a thrown place.</summary>
        static float MezzoLevel(int kind, int x, int y, int seed)
        {
            switch (kind)
            {
                case 0: return Thrown(x, y, seed);
                case 1: return Thrown(x >> 1, y >> 1, seed);
                case 2: return Smooth(x * 0.5f, y * 0.5f, seed);
                case 3: return Smooth(x * 0.25f, y * 0.25f, seed);
            }
            int len = 4 << ((kind - 4) % 3);
            if (kind < 7) return Thrown((x + (int)(Thrown(y, 9, seed) * len)) / len, y, seed);
            int d = x - y;
            return Thrown((x + y + (int)(Thrown(d, 11, seed) * 2 * len)) / (2 * len), d, seed);
        }

        /// <summary>Fragment: copies of the layer, as many as set, each moved by the distance round a circle (the first toward
        /// the angle, the rest evenly after it), and averaged, as a picture shaken while it was taken; each copy's point between
        /// the four nearest, beyond the edges the edge's own.</summary>
        static void Fragment(Color32[] px, Color32[] made, int w, int h, int copies, float apart, float angle)
        {
            float[] p = Premultiplied(px);
            var dx = new float[copies];
            var dy = new float[copies];
            for (int k = 0; k < copies; k++)
            {
                float a = (angle + 360f * k / copies) * Mathf.Deg2Rad;
                dx[k] = Mathf.Cos(a) * apart; dy[k] = -Mathf.Sin(a) * apart;
            }
            var mean = new float[made.Length * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    for (int k = 0; k < copies; k++)
                    {
                        float fx = x - dx[k], fy = y - dy[k];
                        int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
                        float tx = fx - x0, ty = fy - y0;
                        for (int c = 0; c < 4; c++)
                        {
                            float tl = P(p, w, h, x0, y0, c), tr = P(p, w, h, x0 + 1, y0, c);
                            float bl = P(p, w, h, x0, y0 + 1, c), br = P(p, w, h, x0 + 1, y0 + 1, c);
                            float top = tl + (tr - tl) * tx, foot = bl + (br - bl) * tx;
                            mean[o + c] += (top + (foot - top) * ty) / copies;
                        }
                    }
                }
            Straight(mean, made);
        }

        /// <summary>Facet: each point the mean (weighed by how much is seen) of the most even of the four squares, the size out,
        /// that meet at it, the one whose lightness varies least (Kuwahara's filter), so that like colours clump into flat
        /// facets and the edges between them stay sharp. At the layer's edges, the squares' part within it.</summary>
        static void Facet(Color32[] px, Color32[] made, int w, int h, int size)
        {
            float[] p = Premultiplied(px);
            int sw = w + 1;
            // sums from the top left: red, green and blue (weighed), how much is seen, the lightness seen and its square
            var sum = new double[sw * (h + 1) * 6];
            for (int y = 0; y < h; y++)
            {
                double r = 0, g = 0, b = 0, a = 0, l = 0, ll = 0;
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    double seen = LightSeen(px[y * w + x]);
                    r += p[o]; g += p[o + 1]; b += p[o + 2]; a += p[o + 3]; l += seen; ll += seen * seen;
                    int s = ((y + 1) * sw + x + 1) * 6, above = (y * sw + x + 1) * 6;
                    sum[s] = sum[above] + r; sum[s + 1] = sum[above + 1] + g; sum[s + 2] = sum[above + 2] + b;
                    sum[s + 3] = sum[above + 3] + a; sum[s + 4] = sum[above + 4] + l; sum[s + 5] = sum[above + 5] + ll;
                }
            }
            var box = new double[6];
            var best = new double[6];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double least = double.MaxValue;
                    int bestCount = 1;
                    for (int q = 0; q < 4; q++)
                    {
                        int x0 = q % 2 == 0 ? Math.Max(0, x - size) : x, x1 = q % 2 == 0 ? x : Math.Min(w - 1, x + size);
                        int y0 = q < 2 ? Math.Max(0, y - size) : y, y1 = q < 2 ? y : Math.Min(h - 1, y + size);
                        int count = (x1 - x0 + 1) * (y1 - y0 + 1);
                        int ta = (y0 * sw + x0) * 6, tb = (y0 * sw + x1 + 1) * 6, tc = ((y1 + 1) * sw + x0) * 6, td = ((y1 + 1) * sw + x1 + 1) * 6;
                        for (int c = 0; c < 6; c++) box[c] = sum[td + c] - sum[tb + c] - sum[tc + c] + sum[ta + c];
                        double m = box[4] / count, spread = box[5] / count - m * m;
                        if (spread < least - 1e-9) { least = spread; bestCount = count; Array.Copy(box, best, 6); }
                    }
                    double ba = best[3];
                    made[y * w + x] = ba <= 0.5 / 255.0 * bestCount ? new Color32(0, 0, 0, 0)
                        : new Color32(Byte((float)(best[0] / ba)), Byte((float)(best[1] / ba)), Byte((float)(best[2] / ba)), Byte((float)(ba / bestCount)));
                }
        }

        /// <summary>Glowing edges: wherever red, green or blue changes (Sobel's sums, after the layer is smoothed as much as the
        /// smoothness says), widened by the width and as bright as set, on black, as neon is; where the layer is clear, the
        /// glow alone, as much seen as it is bright.</summary>
        static void Glowing(Color32[] px, Color32[] made, int w, int h, int width, float bright, int smooth)
        {
            float[] p = Premultiplied(px);
            Gauss(p, w, h, (smooth - 1) * 0.25f);
            var e = new float[p.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        float tl = P(p, w, h, x - 1, y - 1, c), t = P(p, w, h, x, y - 1, c), tr = P(p, w, h, x + 1, y - 1, c);
                        float l = P(p, w, h, x - 1, y, c), r = P(p, w, h, x + 1, y, c);
                        float bl = P(p, w, h, x - 1, y + 1, c), b = P(p, w, h, x, y + 1, c), br = P(p, w, h, x + 1, y + 1, c);
                        float gx = (tr + 2f * r + br) - (tl + 2f * l + bl), gy = (bl + 2f * b + br) - (tl + 2f * t + tr);
                        // (a step from none to all is 4 to Sobel: made 1)
                        e[o + c] = (float)Math.Sqrt(gx * gx + gy * gy) * 0.25f;
                    }
                }
            Spread(e, w, h, (width - 1) * 0.5f);
            float k = bright * 0.25f;
            for (int i = 0, o = 0; i < made.Length; i++, o += 4)
            {
                float r = Mathf.Clamp01(e[o] * k), g = Mathf.Clamp01(e[o + 1] * k), b = Mathf.Clamp01(e[o + 2] * k);
                e[o] = r; e[o + 1] = g; e[o + 2] = b;
                e[o + 3] = Math.Max(px[i].a / 255f, Math.Max(r, Math.Max(g, b)));
            }
            Straight(e, made);
        }

        /// <summary>Each of red, green and blue made the most of it within the radius (a square's: across, then down), the
        /// points beyond its whole part counted as much as the part over.</summary>
        static void Spread(float[] e, int w, int h, float radius)
        {
            if (radius <= 0f) return;
            int reach = (int)Math.Ceiling(radius);
            var weight = new float[reach + 1];
            for (int d = 1; d <= reach; d++) weight[d] = Mathf.Clamp01(radius + 1f - d);
            var across = new float[e.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        float most = e[o + c];
                        for (int d = 1; d <= reach; d++)
                        {
                            if (x - d >= 0) most = Math.Max(most, e[o - d * 4 + c] * weight[d]);
                            if (x + d < w) most = Math.Max(most, e[o + d * 4 + c] * weight[d]);
                        }
                        across[o + c] = most;
                    }
                }
            int stride = w * 4;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        float most = across[o + c];
                        for (int d = 1; d <= reach; d++)
                        {
                            if (y - d >= 0) most = Math.Max(most, across[o - d * stride + c] * weight[d]);
                            if (y + d < h) most = Math.Max(most, across[o + d * stride + c] * weight[d]);
                        }
                        e[o + c] = most;
                    }
                }
        }

        /// <summary>Extrude: the layer cut into squares of the size from the top left, each raised toward you as a block (or a
        /// pyramid) as tall as the depth at random or as light as it is, seen from a point above the flag's middle (half as
        /// far again as the flag is long, and the depth), so that those further out show their sides. A block's front is its
        /// square of the picture, raised (or the square's one colour), its sides the colour at its edge drawn back; a
        /// pyramid's faces the picture under them; all lit from the top left. Each point is the colour where a line from the
        /// eye through it first meets a block, four lines a point for smooth edges. Squares with nothing painted stay flat,
        /// and those the layer's edges cut, if so set.</summary>
        static void Extrude(Color32[] px, Color32[] made, int w, int h, bool pyramids, int size, float depth, bool byLight, bool solid,
            bool flatCut, int seed)
        {
            float[] p = Premultiplied(px);
            int cw = (w + size - 1) / size, ch = (h + size - 1) / size;
            var tall = new float[cw * ch];
            var mean = new float[cw * ch * 4];
            float tallest = 0f;
            for (int gy = 0; gy < ch; gy++)
                for (int gx = 0; gx < cw; gx++)
                {
                    int x0 = gx * size, y0 = gy * size, x1 = Math.Min(w, x0 + size), y1 = Math.Min(h, y0 + size);
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            int o = (y * w + x) * 4;
                            r += p[o]; g += p[o + 1]; b += p[o + 2]; a += p[o + 3];
                        }
                    int j = gy * cw + gx, n = (x1 - x0) * (y1 - y0);
                    mean[j * 4] = r / n; mean[j * 4 + 1] = g / n; mean[j * 4 + 2] = b / n; mean[j * 4 + 3] = a / n;
                    bool cut = x1 - x0 < size || y1 - y0 < size;
                    if (a / n <= 0.5f / 255f || flatCut && cut) continue;
                    tall[j] = depth * (byLight ? Mathf.Clamp01(Luma(r / n, g / n, b / n)) : Thrown(gx, gy, seed * 13 + 3));
                    tallest = Math.Max(tallest, tall[j]);
                }
            // (a place on the line from the eye is s along it: 0 at the eye, 1 on the flag; the line comes down to a height z
            // at s = 1 - z / eye, so nothing is met before the tallest top's s)
            float eye = 1.5f * Math.Max(w, h) + depth, mx = w * 0.5f, my = h * 0.5f, s0 = Math.Max(0f, 1f - tallest / eye);
            bool flatFronts = solid && !pyramids;
            // (the sides' light, by the way they face: left, right, up and down the flag)
            float[] sides = { 0.35f + 0.65f / 3f, 0.35f, 0.35f + 0.65f * 2f / 3f, 0.35f };
            var sum = new float[4];
            var cuts = new float[6];
            var o4 = new float[made.Length * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    sum[0] = sum[1] = sum[2] = sum[3] = 0f;
                    Cast(x + 0.25f, y + 0.25f); Cast(x + 0.75f, y + 0.25f); Cast(x + 0.25f, y + 0.75f); Cast(x + 0.75f, y + 0.75f);
                    int o = (y * w + x) * 4;
                    for (int c = 0; c < 4; c++) o4[o + c] = sum[c] * 0.25f;
                }
            Straight(o4, made);

            // one line from the eye down through the place (ux, uy) on the flag, its colour added to the sum: square by square
            // out from the middle (as a ray through a grid is walked), the first top, side or pyramid's face it meets
            void Cast(float ux, float uy)
            {
                float dx = ux - mx, dy = uy - my, sIn = s0;
                int ix = Mathf.Clamp((int)Math.Floor((mx + dx * s0) / size), 0, cw - 1), iy = Mathf.Clamp((int)Math.Floor((my + dy * s0) / size), 0, ch - 1);
                int stepX = dx > 0f ? 1 : dx < 0f ? -1 : 0, stepY = dy > 0f ? 1 : dy < 0f ? -1 : 0;
                float nextX = stepX > 0 ? ((ix + 1) * size - mx) / dx : stepX < 0 ? (ix * size - mx) / dx : float.MaxValue;
                float nextY = stepY > 0 ? ((iy + 1) * size - my) / dy : stepY < 0 ? (iy * size - my) / dy : float.MaxValue;
                float apartX = stepX != 0 ? size / Math.Abs(dx) : float.MaxValue, apartY = stepY != 0 ? size / Math.Abs(dy) : float.MaxValue;
                int side = -1;
                while (true)
                {
                    int j = iy * cw + ix, sx0 = ix * size, sy0 = iy * size, sx1 = Math.Min(w, sx0 + size), sy1 = Math.Min(h, sy0 + size);
                    float sOut = Math.Min(1f, Math.Min(nextX, nextY)), z = tall[j];
                    if (!pyramids)
                    {
                        float sTop = 1f - z / eye;
                        if (side >= 0 && sTop <= sIn) { Lay(j, mx + dx * sIn, my + dy * sIn, sx0, sy0, sx1, sy1, sides[side]); return; }
                        if (sTop <= sOut)
                        {
                            float s = Math.Max(sTop, sIn);
                            Lay(j, mx + dx * s, my + dy * s, sx0, sy0, sx1, sy1, 1f);
                            return;
                        }
                    }
                    else if (eye * (1f - sOut) <= z)
                    {
                        float half = size * 0.5f, ax = sx0 + half, ay = sy0 + half;
                        float s = PyramidHit(sIn, sOut, mx, my, dx, dy, ax, ay, half, z, eye, cuts);
                        if (s >= 0f)
                        {
                            float hx = mx + dx * s, hy = my + dy * s, rx = hx - ax, ry = hy - ay, steep = z / half;
                            float lit = Math.Abs(rx) >= Math.Abs(ry) ? 3f - Math.Sign(rx) * steep : 3f - 2f * Math.Sign(ry) * steep;
                            Lay(j, hx, hy, sx0, sy0, sx1, sy1, 0.35f + 0.65f * Math.Max(0f, lit) / (3f * (float)Math.Sqrt(1f + steep * steep)));
                            return;
                        }
                    }
                    if (sOut >= 1f) { Lay(j, ux, uy, sx0, sy0, sx1, sy1, 1f); return; }
                    if (nextX < nextY) { sIn = nextX; ix += stepX; nextX += apartX; side = stepX > 0 ? 0 : 1; }
                    else { sIn = nextY; iy += stepY; nextY += apartY; side = stepY > 0 ? 2 : 3; }
                    if (ix < 0 || ix >= cw || iy < 0 || iy >= ch) return;
                }
            }

            // the colour met, at (hx, hy) over the square (its own point there, or its one colour), lit as much as said
            void Lay(int j, float hx, float hy, int sx0, int sy0, int sx1, int sy1, float light)
            {
                if (flatFronts)
                {
                    for (int c = 0; c < 4; c++) sum[c] += c < 3 ? mean[j * 4 + c] * light : mean[j * 4 + c];
                    return;
                }
                int lx = Mathf.Clamp((int)Math.Floor(hx), sx0, sx1 - 1), ly = Mathf.Clamp((int)Math.Floor(hy), sy0, sy1 - 1);
                int at = (ly * w + lx) * 4;
                for (int c = 0; c < 4; c++) sum[c] += c < 3 ? p[at + c] * light : p[at + c];
            }
        }

        /// <summary>Where (s: 0 at the eye, 1 on the flag) a line from the eye first meets a pyramid between sIn and sOut, or -1.
        /// The line's height over the pyramid's is straight between the places where the face under it changes (the pyramid's
        /// middle row and column and its two slants), so each piece between them is solved exactly.</summary>
        static float PyramidHit(float sIn, float sOut, float mx, float my, float dx, float dy, float ax, float ay, float half, float z,
            float eye, float[] cuts)
        {
            int n = 0;
            cuts[n++] = sIn;
            if (dx != 0f) Cut((ax - mx) / dx);
            if (dy != 0f) Cut((ay - my) / dy);
            if (dx != dy) Cut((ax - mx - ay + my) / (dx - dy));
            if (dx != -dy) Cut((ax - mx + ay - my) / (dx + dy));
            cuts[n++] = sOut;
            Array.Sort(cuts, 0, n);
            float before = Above(cuts[0]);
            if (before <= 0f) return cuts[0];
            for (int i = 1; i < n; i++)
            {
                float after = Above(cuts[i]);
                if (after <= 0f) return cuts[i - 1] + (cuts[i] - cuts[i - 1]) * before / (before - after);
                before = after;
            }
            return -1f;

            void Cut(float s) { if (s > sIn && s < sOut) cuts[n++] = s; }
            float Above(float s) => eye * (1f - s) - z * Math.Max(0f, 1f - Math.Max(Math.Abs(mx + dx * s - ax), Math.Abs(my + dy * s - ay)) / half);
        }

        /// <summary>Oil paint: the colours drawn along brush strokes, and the paint's relief lit. The strokes follow the edges
        /// between colours (the flow of the lightness's slopes, their products smoothed: the structure tensor's), and where there
        /// are none they wander (an angle from smooth noise), the two blended by how strong the edge is. Each point's colour is
        /// the mean along its stroke, traced from it both ways (line integral convolution), as far as the cleanliness and the
        /// stylization say, after a blur as small as the stylization; the paint's height is noise drawn along the strokes in the
        /// same way, broad (as thick as the scale) and fine (the bristles' grooves), lit from the angle as a surface is, with
        /// highlights as strong as the shine. Where the paint is flat the colours are as they were.</summary>
        static void OilPaint(Color32[] px, Color32[] made, int w, int h, float style, float clean, float scale, float bristle, float angle,
            float shine, bool unlit, int seed)
        {
            float[] p = Premultiplied(px);
            int n = w * h;
            // the structure tensor: the slopes of the lightness seen (a little smoothed), their products smoothed
            var tensor = new float[n * 4];
            var light = new float[n * 4];
            for (int i = 0; i < n; i++) light[i * 4] = Luma(p[i * 4], p[i * 4 + 1], p[i * 4 + 2]);
            Gauss(light, w, h, 1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float gx = (P(light, w, h, x + 1, y, 0) - P(light, w, h, x - 1, y, 0)) * 0.5f;
                    float gy = (P(light, w, h, x, y + 1, 0) - P(light, w, h, x, y - 1, 0)) * 0.5f;
                    int o = (y * w + x) * 4;
                    tensor[o] = gx * gx; tensor[o + 1] = gx * gy; tensor[o + 2] = gy * gy;
                }
            Gauss(tensor, w, h, 2.5f);
            // the strokes' way at each point (as an angle doubled, so that a way and its opposite are one): along the edge
            // where there is one, else the noise's
            var fx = new float[n];
            var fy = new float[n];
            float wander = 1f / (16f + scale * 2f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, o = i * 4;
                    float e = tensor[o], f = tensor[o + 1], g = tensor[o + 2];
                    float ax = g - e, ay = -2f * f, len = (float)Math.Sqrt(ax * ax + ay * ay);
                    // (the smoothing's running sums can leave a hair below naught where there is nothing)
                    float edge = len > 1e-12f ? Mathf.Clamp01((float)Math.Sqrt(Math.Max(0f, e + g)) * 12f) : 0f;
                    float twice = Smooth(x * wander, y * wander, seed * 17 + 5) * 4f * Mathf.PI;
                    float vx = (edge > 0f ? ax / len * edge : 0f) + Mathf.Cos(twice) * (1f - edge);
                    float vy = (edge > 0f ? ay / len * edge : 0f) + Mathf.Sin(twice) * (1f - edge);
                    float half = 0.5f * (float)Math.Atan2(vy, vx);
                    fx[i] = Mathf.Cos(half); fy[i] = Mathf.Sin(half);
                }
            // the paint's two noises: broad, about as wide as the scale says, and fine, a point's own (the bristles)
            var broad = new float[n];
            var fine = new float[n];
            float bs = 1f / (1.5f + scale * 0.5f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    broad[y * w + x] = Smooth(x * bs, y * bs, seed * 17 + 7);
                    fine[y * w + x] = Thrown(x, y, seed * 17 + 9);
                }
            float[] c = p;
            if (style > 0.5f) { c = (float[])p.Clone(); Gauss(c, w, h, style * 0.1f); }
            int strokeLen = 2 + (int)Math.Round(clean * 1.4f), colourLen = (int)Math.Round(strokeLen * Mathf.Clamp01(style / 10f));
            // (the fine noise's spread, kept as a point's own however long the stroke: its mean's spread is smaller by the
            // weights' sum over the root of their squares' sum)
            float sumW = 1f, sumW2 = 1f;
            for (int k = 1; k <= strokeLen; k++) { float wk = 1f - k / (strokeLen + 1f); sumW += 2f * wk; sumW2 += 2f * wk * wk; }
            float fineGain = sumW / (float)Math.Sqrt(sumW2);
            var o4 = new float[n * 4];
            var height = new float[n];
            float thick = scale / 10f * 3f, groove = bristle / 10f * 0.8f * fineGain;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float cw = 1f, r = c[i * 4], g = c[i * 4 + 1], b = c[i * 4 + 2], a = c[i * 4 + 3];
                    float nw = 1f, nb = broad[i], nf = fine[i];
                    for (int way = -1; way <= 1; way += 2)
                    {
                        float sx = x + 0.5f, sy = y + 0.5f, dx = fx[i] * way, dy = fy[i] * way;
                        for (int k = 1; k <= strokeLen; k++)
                        {
                            sx += dx; sy += dy;
                            if (!(sx >= 0f && sy >= 0f && sx < w && sy < h)) break;
                            int j = (int)sy * w + (int)sx;
                            float ndx = fx[j], ndy = fy[j];
                            if (ndx * dx + ndy * dy < 0f) { ndx = -ndx; ndy = -ndy; }
                            dx = ndx; dy = ndy;
                            float wk = 1f - k / (strokeLen + 1f);
                            nw += wk; nb += broad[j] * wk; nf += fine[j] * wk;
                            if (k <= colourLen)
                            {
                                float ck = 1f - k / (colourLen + 1f);
                                cw += ck; r += c[j * 4] * ck; g += c[j * 4 + 1] * ck; b += c[j * 4 + 2] * ck; a += c[j * 4 + 3] * ck;
                            }
                        }
                    }
                    o4[i * 4] = r / cw; o4[i * 4 + 1] = g / cw; o4[i * 4 + 2] = b / cw; o4[i * 4 + 3] = a / cw;
                    height[i] = thick * (nb / nw - 0.5f) + groove * (nf / nw - 0.5f);
                }
            if (!unlit && (thick > 0f || groove > 0f))
            {
                // lit from the angle (from the right, round toward the top), 40 degrees above the flag; a flat place as it was
                float rad = angle * Mathf.Deg2Rad, up = 40f * Mathf.Deg2Rad;
                float lx = Mathf.Cos(rad) * Mathf.Cos(up), ly = -Mathf.Sin(rad) * Mathf.Cos(up), lz = Mathf.Sin(up);
                float hx = lx, hy = ly, hz = lz + 1f, hl = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                hx /= hl; hy /= hl; hz /= hl;
                float flatGloss = (float)Math.Pow(hz, 30.0), contrast = 0.7f + 0.03f * shine, gloss = shine / 10f * 0.7f;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        float nx = -(height[y * w + Math.Min(w - 1, x + 1)] - height[y * w + Math.Max(0, x - 1)]) * 0.5f;
                        float ny = -(height[Math.Min(h - 1, y + 1) * w + x] - height[Math.Max(0, y - 1) * w + x]) * 0.5f;
                        float nl = (float)Math.Sqrt(nx * nx + ny * ny + 1f);
                        nx /= nl; ny /= nl;
                        float nz = 1f / nl;
                        float shade = Math.Max(0f, 1f + contrast * ((nx * lx + ny * ly + nz * lz) / lz - 1f));
                        float shineHere = gloss * Math.Max(0f, (float)Math.Pow(Math.Max(0f, nx * hx + ny * hy + nz * hz), 30.0) - flatGloss);
                        float seen = o4[i * 4 + 3];
                        for (int k = 0; k < 3; k++) o4[i * 4 + k] = o4[i * 4 + k] * shade + shineHere * seen;
                    }
            }
            Straight(o4, made);
        }

        /// <summary>The clouds' share of the second colour at a point: fractal value noise, each octave half as big and half as
        /// strong, spread out about its middle (where the sum mostly lies) so that both colours are seen.</summary>
        static float CloudAt(int x, int y, float size, int detail, int seed)
        {
            float sum = 0f, most = 0f, at = 1f, f = 1f / size;
            for (int o = 0; o < detail; o++) { sum += at * Smooth((x + 0.5f) * f, (y + 0.5f) * f, seed * 31 + o); most += at; at *= 0.5f; f *= 2f; }
            return Mathf.Clamp01((sum / most - 0.5f) * 1.8f + 0.5f);
        }

        /// <summary>The clouds taken from the layer's colours as a difference (each of red, green and blue the one less the other,
        /// never below naught); where the layer is part clear, as if painted over the clouds, so its clear places are the clouds
        /// alone (or stay clear, with `only`).</summary>
        static void DiffClouds(Color32[] px, Color32[] made, int w, int h, float size, int detail, bool only, int seed)
        {
            Color a = Strokes.ink, b = Strokes.ink2;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Color c = Color.Lerp(a, b, CloudAt(x, y, size, detail, seed));
                    Color32 q = px[i];
                    float s = q.a / 255f;
                    float r = Mathf.Lerp(c.r, Math.Abs(q.r / 255f - c.r), s), g = Mathf.Lerp(c.g, Math.Abs(q.g / 255f - c.g), s);
                    float bl = Mathf.Lerp(c.b, Math.Abs(q.b / 255f - c.b), s);
                    made[i] = new Color32(Byte(r), Byte(g), Byte(bl), only ? q.a : (byte)255);
                }
        }

        /// <summary>Fibres down the layer in the two colours: each column of points its own streaks (value noise down it, begun
        /// at its own place, fresh at every column; three octaves), as long as the variance is small; softened across as the
        /// strength is small, and spread about their middle, starker, as it is great.</summary>
        static void Fibers(Color32[] px, Color32[] made, int w, int h, float variance, float strength, bool only, int seed)
        {
            int n = w * h;
            var t = new float[n];
            float len = 4f + 300f / variance;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    float sum = 0f, most = 0f, at = 1f, l = len;
                    for (int o = 0; o < 3; o++)
                    {
                        float s = y / l + Thrown(x, o, seed * 13 + 3) * 8f;
                        int j = (int)Math.Floor(s);
                        float f = s - j;
                        f = f * f * (3f - 2f * f);
                        float v0 = Thrown(x, j, seed * 13 + 11 + o * 7), v1 = Thrown(x, j + 1, seed * 13 + 11 + o * 7);
                        sum += at * (v0 + (v1 - v0) * f);
                        most += at;
                        at *= 0.5f;
                        l *= 0.5f;
                    }
                    t[y * w + x] = sum / most;
                }
            int r = Math.Max(0, (int)Math.Round(3f / (float)Math.Sqrt(strength) - 0.4f));
            if (r > 0)
            {
                var row = new float[w];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float s = 0f;
                        for (int d = -r; d <= r; d++) s += t[y * w + Mathf.Clamp(x + d, 0, w - 1)];
                        row[x] = s / (2 * r + 1);
                    }
                    Array.Copy(row, 0, t, y * w, w);
                }
            }
            // (spread about their own middle to a spread the strength says, whatever the throw: both colours seen)
            double mean = 0, sq = 0;
            for (int i = 0; i < n; i++) { mean += t[i]; sq += t[i] * (double)t[i]; }
            mean /= n;
            float spread = (float)Math.Sqrt(Math.Max(1e-12, sq / n - mean * mean)), want = 0.22f + 0.3f * (strength - 1f) / 63f;
            Color a = Strokes.ink, b = Strokes.ink2;
            for (int i = 0; i < n; i++)
            {
                Color c = Color.Lerp(a, b, Mathf.Clamp01(0.5f + (t[i] - (float)mean) / spread * want));
                made[i] = new Color32(Byte(c.r), Byte(c.g), Byte(c.b), only ? px[i].a : (byte)255);
            }
        }

        /// <summary>Lit by one light, as a paint program's lighting effects (its knobs as in the help): the layer's colours a
        /// surface's, raised by a texture if one is chosen (a little smoothed), under a spot (above its oval's near end), a point
        /// (above it) or a light from far away (45 degrees up); a room's light about it, a shine toward the eye straight above;
        /// `brush` lights it in the brush's colour, not white.</summary>
        static void Lighting(Color32[] px, Color32[] made, int w, int h, float[] v, bool brush)
        {
            float[] p = Premultiplied(px);
            int n = w * h;
            int kind = Mathf.Clamp((int)Math.Round(v[2]), 0, 2), texture = Mathf.Clamp((int)Math.Round(v[11]), 0, 5);
            float cx = v[0] / 100f * w, cy = v[1] / 100f * h, rad = v[3] * Mathf.Deg2Rad;
            float ux = Mathf.Cos(rad), uy = -Mathf.Sin(rad);
            float reach = Math.Max(1f, v[4] / 100f * h), hot = Mathf.Clamp01(v[5] / 100f);
            float intensity = v[6] / 50f, exposure = Mathf.Pow(2f, v[7] / 50f);
            float g01 = (v[8] + 100f) / 200f, m01 = (v[9] + 100f) / 200f, ambient = (v[10] + 100f) / 200f * 0.6f;
            float power = 4f + 60f * g01, gloss = 0.8f * g01;
            Color light = brush ? Strokes.ink : Color.white;
            float[] bump = null;
            if (texture > 0 && v[12] > 0f)
            {
                bump = new float[n * 4];
                float tall = v[12] / 100f * 12f;
                for (int i = 0; i < n; i++)
                {
                    float r = p[i * 4], g = p[i * 4 + 1], b = p[i * 4 + 2];
                    float c = texture == 1 ? Luma(r, g, b) : texture == 2 ? r : texture == 3 ? g : texture == 4 ? b : p[i * 4 + 3];
                    bump[i * 4] = c * tall;
                }
                Gauss(bump, w, h, 1f);
            }
            // where the light is, and how much a flat place facing straight up is lit where it is brightest
            float a2 = reach * 0.5f, b2 = a2 * 0.55f, lx, ly, lz, flat;
            if (kind == 0) { lx = cx - ux * a2; ly = cy - uy * a2; lz = a2 * 0.6f; flat = lz / (float)Math.Sqrt(a2 * a2 + lz * lz); }
            else if (kind == 1) { lx = cx; ly = cy; lz = reach * 0.3f; flat = 1f; }
            else
            {
                float e = 45f * Mathf.Deg2Rad;
                lx = -ux * Mathf.Cos(e); ly = -uy * Mathf.Cos(e); lz = Mathf.Sin(e); flat = lz;
            }
            var o4 = new float[n * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float nx = 0f, ny = 0f, nz = 1f;
                    if (bump != null)
                    {
                        nx = -(bump[(y * w + Math.Min(w - 1, x + 1)) * 4] - bump[(y * w + Math.Max(0, x - 1)) * 4]) * 0.5f;
                        ny = -(bump[(Math.Min(h - 1, y + 1) * w + x) * 4] - bump[(Math.Max(0, y - 1) * w + x) * 4]) * 0.5f;
                        float nl = (float)Math.Sqrt(nx * nx + ny * ny + 1f);
                        nx /= nl; ny /= nl; nz = 1f / nl;
                    }
                    float sx = x + 0.5f, sy = y + 0.5f, dx, dy, dz, fall;
                    if (kind == 2) { dx = lx; dy = ly; dz = lz; fall = 1f; }
                    else
                    {
                        dx = lx - sx; dy = ly - sy; dz = lz;
                        float dl = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        dx /= dl; dy /= dl; dz /= dl;
                        float qx = sx - cx, qy = sy - cy;
                        if (kind == 1)
                        {
                            float d2 = (qx * qx + qy * qy) / (reach * reach);
                            fall = d2 >= 1f ? 0f : (1f - d2) * (1f - d2);
                        }
                        else
                        {
                            float along = (qx * ux + qy * uy) / a2, across = (-qx * uy + qy * ux) / b2;
                            float ell = (float)Math.Sqrt(along * along + across * across);
                            fall = ell >= 1f ? 0f : ell <= hot ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (ell - hot) / (1f - hot));
                        }
                    }
                    float diffuse = Math.Max(0f, nx * dx + ny * dy + nz * dz) / flat * fall;
                    float hx = dx, hy = dy, hz = dz + 1f, hl = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                    float shine = fall * gloss * Math.Max(0f, intensity) * (float)Math.Pow(Math.Max(0f, (nx * hx + ny * hy + nz * hz) / hl), power);
                    float seen = p[i * 4 + 3];
                    for (int k = 0; k < 3; k++)
                    {
                        float albedo = p[i * 4 + k], lc = k == 0 ? light.r : k == 1 ? light.g : light.b;
                        // (plastic shines in the light's colour, metal in its own)
                        float sc = Mathf.Lerp(lc * seen, albedo, m01);
                        o4[i * 4 + k] = (albedo * (ambient + intensity * diffuse * lc) + shine * sc) * exposure;
                    }
                    o4[i * 4 + 3] = seen;
                }
            Straight(o4, made);
        }

        /// <summary>Each point taken from where `from` says (a place among the points, from the top left: a point's middle is half
        /// a point in), between the four nearest; beyond the edges, clear.</summary>
        static void Warp(Color32[] px, Color32[] made, int w, int h, Func<float, float, Vector2> from)
        {
            float[] p = Premultiplied(px);
            var o = new float[p.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Vector2 s = from(x + 0.5f, y + 0.5f);
                    float sx = s.x - 0.5f, sy = s.y - 0.5f;
                    int x0 = (int)Math.Floor(sx), y0 = (int)Math.Floor(sy);
                    float fx = sx - x0, fy = sy - y0;
                    int i = (y * w + x) * 4;
                    Tap(p, w, h, x0, y0, (1f - fx) * (1f - fy), o, i);
                    Tap(p, w, h, x0 + 1, y0, fx * (1f - fy), o, i);
                    Tap(p, w, h, x0, y0 + 1, (1f - fx) * fy, o, i);
                    Tap(p, w, h, x0 + 1, y0 + 1, fx * fy, o, i);
                }
            Straight(o, made);
        }

        static void Tap(float[] p, int w, int h, int x, int y, float k, float[] o, int i)
        {
            if (k <= 0f || x < 0 || y < 0 || x >= w || y >= h) return;
            int j = (y * w + x) * 4;
            o[i] += p[j] * k; o[i + 1] += p[j + 1] * k; o[i + 2] += p[j + 2] * k; o[i + 3] += p[j + 3] * k;
        }

        /// <summary>A motion blur: each point the mean of those along a line through it, at this angle (up the flag for more than
        /// nothing) and this many points long; beyond the edges, clear.</summary>
        static void Motion(Color32[] px, Color32[] made, int w, int h, float angle, int n)
        {
            float[] p = Premultiplied(px);
            var o = new float[p.Length];
            double t0 = angle * Math.PI / 180.0;
            float dx = (float)Math.Cos(t0), dy = -(float)Math.Sin(t0);
            // (the same steps from every point: whole points, as a point's place plus a step's, rounded, is the point's plus the step's)
            var ox = new int[n + 1];
            var oy = new int[n + 1];
            for (int s = 0; s <= n; s++)
            {
                float t = s - n * 0.5f;
                ox[s] = (int)Math.Floor(0.5f + dx * t);
                oy[s] = (int)Math.Floor(0.5f + dy * t);
            }
            float inv = 1f / (n + 1);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int s = 0; s <= n; s++)
                    {
                        int sx = x + ox[s], sy = y + oy[s];
                        if (sx < 0 || sy < 0 || sx >= w || sy >= h) continue;
                        int j = (sy * w + sx) * 4;
                        r += p[j]; g += p[j + 1]; b += p[j + 2]; a += p[j + 3];
                    }
                    int i = (y * w + x) * 4;
                    o[i] = r * inv; o[i + 1] = g * inv; o[i + 2] = b * inv; o[i + 3] = a * inv;
                }
            Straight(o, made);
        }

        /// <summary>A radial blur about the middle: each point the mean of those along an arc through it round the middle (a spin, up
        /// to 90 degrees all told) or along the line through it from the middle (a zoom, up to as far again), between the four nearest
        /// points each; more of them the further it reaches, up to 48.</summary>
        static void Radial(Color32[] px, Color32[] made, int w, int h, float amount, bool zoom)
        {
            float[] p = Premultiplied(px);
            var o = new float[p.Length];
            float cx = w * 0.5f, cy = h * 0.5f;
            float spin = amount * (float)Math.PI * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d = (float)Math.Sqrt(dx * dx + dy * dy);
                    int n = Math.Max(1, Math.Min(48, (int)(d * (zoom ? amount : spin)) + 1));
                    int i = (y * w + x) * 4;
                    float k = 1f / n;
                    for (int s = 0; s < n; s++)
                    {
                        float f = n == 1 ? 0f : (float)s / (n - 1) - 0.5f;
                        float sx, sy;
                        if (zoom) { float m = 1f + f * amount; sx = cx + dx * m; sy = cy + dy * m; }
                        else
                        {
                            float a = f * spin, c = (float)Math.Cos(a), sn = (float)Math.Sin(a);
                            sx = cx + dx * c - dy * sn; sy = cy + dx * sn + dy * c;
                        }
                        sx -= 0.5f; sy -= 0.5f;
                        int x0 = (int)Math.Floor(sx), y0 = (int)Math.Floor(sy);
                        float fx = sx - x0, fy = sy - y0;
                        Tap(p, w, h, x0, y0, (1f - fx) * (1f - fy) * k, o, i);
                        Tap(p, w, h, x0 + 1, y0, fx * (1f - fy) * k, o, i);
                        Tap(p, w, h, x0, y0 + 1, (1f - fx) * fy * k, o, i);
                        Tap(p, w, h, x0 + 1, y0 + 1, fx * fy * k, o, i);
                    }
                }
            Straight(o, made);
        }

        /// <summary>Crystals: a seed thrown in each square of the size given (the same for the same throw), and each point the colour
        /// of the layer where the nearest seed is.</summary>
        static void Crystals(Color32[] px, Color32[] made, int w, int h, int size, int seed)
        {
            int gw = w / size + 2, gh = h / size + 2;
            var sx = new float[gw * gh];
            var sy = new float[gw * gh];
            for (int gy = 0; gy < gh; gy++)
                for (int gx = 0; gx < gw; gx++)
                {
                    sx[gy * gw + gx] = (gx + Thrown(gx, gy, seed * 7 + 1)) * size;
                    sy[gy * gw + gx] = (gy + Thrown(gx, gy, seed * 7 + 2)) * size;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int cgx = x / size, cgy = y / size, best = -1;
                    float near = float.MaxValue;
                    // (two squares round: a seed in the next square but one can be the nearest)
                    for (int gy = Math.Max(0, cgy - 2); gy <= Math.Min(gh - 1, cgy + 2); gy++)
                        for (int gx = Math.Max(0, cgx - 2); gx <= Math.Min(gw - 1, cgx + 2); gx++)
                        {
                            int j = gy * gw + gx;
                            float ddx = sx[j] - (x + 0.5f), ddy = sy[j] - (y + 0.5f), dd = ddx * ddx + ddy * ddy;
                            if (dd < near) { near = dd; best = j; }
                        }
                    int px0 = Math.Max(0, Math.Min(w - 1, (int)sx[best])), py0 = Math.Max(0, Math.Min(h - 1, (int)sy[best]));
                    made[y * w + x] = px[py0 * w + px0];
                }
        }

        /// <summary>Value noise, 0 to 1: a number thrown at each whole place, the same for the same throw, and smoothly between them.</summary>
        static float Smooth(float x, float y, int seed)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Thrown(x0, y0, seed), b = Thrown(x0 + 1, y0, seed), c = Thrown(x0, y0 + 1, seed), d = Thrown(x0 + 1, y0 + 1, seed);
            return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
        }

        static float Thrown(int x, int y, int seed)
        {
            unchecked
            {
                uint k = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                k = (k ^ (k >> 13)) * 1274126177u;
                k ^= k >> 16;
                return (k & 0xFFFFFF) / 16777215f;
            }
        }

        static void Straight(float[] p, Color32[] made)
        {
            for (int i = 0, o = 0; i < made.Length; i++, o += 4)
            {
                float a = p[o + 3];
                if (a <= 0.5f / 255f) { made[i] = new Color32(0, 0, 0, 0); continue; }
                made[i] = new Color32(Byte(p[o] / a), Byte(p[o + 1] / a), Byte(p[o + 2] / a), Byte(a));
            }
        }

        /// <summary>A Gaussian blur of about this radius (its sigma), as three box blurs one after another, across and down; the
        /// points beyond the edges as those at them.</summary>
        static void Gauss(float[] p, int w, int h, float sigma)
        {
            if (sigma < 0.3f) return;
            int[] sizes = Boxes(sigma, 3);
            var tmp = new float[p.Length];
            foreach (int size in sizes)
            {
                int r = (size - 1) / 2;
                if (r < 1) continue;
                BoxAcross(p, tmp, w, h, r);
                BoxDown(tmp, p, w, h, r);
            }
        }

        /// <summary>The widths of n box blurs one after another that come nearest a Gaussian of this sigma.</summary>
        static int[] Boxes(float sigma, int n)
        {
            double ideal = Math.Sqrt(12.0 * sigma * sigma / n + 1.0);
            int wl = (int)Math.Floor(ideal);
            if (wl % 2 == 0) wl--;
            int wu = wl + 2;
            double mIdeal = (12.0 * sigma * sigma - n * wl * wl - 4.0 * n * wl - 3.0 * n) / (-4.0 * wl - 4.0);
            int m = (int)Math.Round(mIdeal);
            var sizes = new int[n];
            for (int i = 0; i < n; i++) sizes[i] = i < m ? wl : wu;
            return sizes;
        }

        static void BoxAcross(float[] from, float[] to, int w, int h, int r)
        {
            float k = 1f / (r + r + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w * 4;
                for (int c = 0; c < 4; c++)
                {
                    float first = from[row + c], last = from[row + (w - 1) * 4 + c];
                    float sum = first * (r + 1);
                    for (int x = 0; x < r; x++) sum += from[row + Math.Min(x, w - 1) * 4 + c];
                    for (int x = 0; x < w; x++)
                    {
                        int add = x + r, take = x - r - 1;
                        sum += add < w ? from[row + add * 4 + c] : last;
                        sum -= take >= 0 ? from[row + take * 4 + c] : first;
                        to[row + x * 4 + c] = sum * k;
                    }
                }
            }
        }

        static void BoxDown(float[] from, float[] to, int w, int h, int r)
        {
            float k = 1f / (r + r + 1);
            int stride = w * 4;
            for (int x = 0; x < w; x++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int col = x * 4 + c;
                    float first = from[col], last = from[(h - 1) * stride + col];
                    float sum = first * (r + 1);
                    for (int y = 0; y < r; y++) sum += from[Math.Min(y, h - 1) * stride + col];
                    for (int y = 0; y < h; y++)
                    {
                        int add = y + r, take = y - r - 1;
                        sum += add < h ? from[add * stride + col] : last;
                        sum -= take >= 0 ? from[take * stride + col] : first;
                        to[y * stride + col] = sum * k;
                    }
                }
            }
        }

        /// <summary>The unsharp mask: each colour moved away from the colour blurred round it, by the amount; each of red, green
        /// and blue that differs from its blur by less than the threshold (in levels of 255) left as it was; how much is seen
        /// kept.</summary>
        static void Sharpen(Color32[] px, Color32[] made, int w, int h, float amount, float radius, float threshold)
        {
            float[] blur = Premultiplied(px);
            Gauss(blur, w, h, radius);
            float t = Mathf.Clamp(threshold, 0f, 255f) / 255f;
            for (int i = 0, o = 0; i < px.Length; i++, o += 4)
            {
                Color32 c = px[i];
                float a = blur[o + 3];
                if (c.a == 0 || a <= 0.5f / 255f) { made[i] = c; continue; }
                float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f;
                float dr = r - blur[o] / a, dg = g - blur[o + 1] / a, db = b - blur[o + 2] / a;
                if (Math.Abs(dr) < t) dr = 0f;
                if (Math.Abs(dg) < t) dg = 0f;
                if (Math.Abs(db) < t) db = 0f;
                made[i] = new Color32(Byte(r + dr * amount), Byte(g + dg * amount), Byte(b + db * amount), c.a);
            }
        }

        /// <summary>The surface blur: each of red, green and blue the average of the same in a square round it, as far as the
        /// radius, each weighed by how near it is to the middle's (falling straight to naught at the threshold, in levels of
        /// 255) and by how much of it is seen; so flat parts and a grain are smoothed and the edges between colours kept. Past a
        /// radius of 6, thirteen places of the square each way (at even steps, the middle and the edges among them), the time
        /// kept short. How much is seen kept.</summary>
        static void SurfaceBlur(Color32[] px, Color32[] made, int w, int h, int radius, float threshold)
        {
            int n = w * h;
            var near = new float[256];
            for (int d = 0; d < 256; d++) near[d] = Math.Max(0f, 1f - d / threshold);
            var r8 = new int[n];
            var g8 = new int[n];
            var b8 = new int[n];
            var seen = new float[n];
            for (int i = 0; i < n; i++) { r8[i] = px[i].r; g8[i] = px[i].g; b8[i] = px[i].b; seen[i] = px[i].a / 255f; }
            // (the places taken each way from the middle: every one as far as the radius, or thirteen spread over it)
            int[] offs;
            if (radius <= 6) { offs = new int[radius * 2 + 1]; for (int k = 0; k < offs.Length; k++) offs[k] = k - radius; }
            else { offs = new int[13]; for (int k = 0; k < 13; k++) offs[k] = (int)Math.Round((k - 6) * radius / 6.0); }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (px[i].a == 0) { made[i] = px[i]; continue; }
                    int cr = r8[i], cg = g8[i], cb = b8[i];
                    float sr = 0f, sg = 0f, sb = 0f, kr = 0f, kg = 0f, kb = 0f;
                    foreach (int dy in offs)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= h) continue;
                        int row = yy * w;
                        foreach (int dx in offs)
                        {
                            int xx = x + dx;
                            if (xx < 0 || xx >= w) continue;
                            int j = row + xx;
                            float e = seen[j];
                            if (e <= 0f) continue;
                            int qr = r8[j], qg = g8[j], qb = b8[j];
                            float er = near[qr > cr ? qr - cr : cr - qr] * e, eg = near[qg > cg ? qg - cg : cg - qg] * e;
                            float eb = near[qb > cb ? qb - cb : cb - qb] * e;
                            sr += qr * er; kr += er;
                            sg += qg * eg; kg += eg;
                            sb += qb * eb; kb += eb;
                        }
                    }
                    // (the middle itself always counts fully, so the sums are never naught)
                    made[i] = new Color32((byte)Mathf.RoundToInt(sr / kr), (byte)Mathf.RoundToInt(sg / kg), (byte)Mathf.RoundToInt(sb / kb), px[i].a);
                }
        }

        /// <summary>The high pass: each colour less the colour blurred round it (as far as the radius), about a middle grey, so
        /// that what is flat is grey and the edges stand out from it; with grey, the lightness of that (Rec. 709's) alone, the
        /// same in red, green and blue. How much is seen kept.</summary>
        static void HighPass(Color32[] px, Color32[] made, int w, int h, float radius, bool grey)
        {
            float[] blur = Premultiplied(px);
            Gauss(blur, w, h, radius);
            for (int i = 0, o = 0; i < px.Length; i++, o += 4)
            {
                Color32 c = px[i];
                float a = blur[o + 3];
                if (c.a == 0) { made[i] = c; continue; }
                float dr = 0f, dg = 0f, db = 0f;
                if (a > 0.5f / 255f)
                {
                    dr = c.r / 255f - blur[o] / a;
                    dg = c.g / 255f - blur[o + 1] / a;
                    db = c.b / 255f - blur[o + 2] / a;
                }
                if (grey) dr = dg = db = 0.2126f * dr + 0.7152f * dg + 0.0722f * db;
                made[i] = new Color32(Byte(0.5f + dr), Byte(0.5f + dg), Byte(0.5f + db), c.a);
            }
        }

        /// <summary>Displaced by a map, as a paint program's: each point taken from as far across as the map's red is from the
        /// middle grey (128) and as far down as its green (with lightness, its lightness both ways), at a hundred per cent its
        /// level less 128 points (lighter: from further right and down, so the layer moves left and up); the map two clouds,
        /// the layer's own colours, or another layer's points (`map`, mw by mh, stretched or tiled), none of it moving where the
        /// map is clear; what comes from past the edges wrapped round, or the edge's own. Without the other layer, as it was.</summary>
        static void Displace(Color32[] px, Color32[] made, int w, int h, float[] v, bool lightness, int seed, Color32[] map, int mw, int mh)
        {
            int source = Mathf.Clamp((int)Math.Round(v[2]), 0, 2);
            if (source == 2 && (map == null || mw <= 0 || mh <= 0 || map.Length < mw * mh)) { Array.Copy(px, made, px.Length); return; }
            // (points moved: the map's level less 128, the middle grey, times the per cent: -128 to 127 at a hundred)
            float ax = v[0] / 100f, ay = v[1] / 100f, size = Math.Max(4f, v[5]);
            bool tiled = v[3] >= 0.5f, wrap = v[4] < 0.5f;
            var dx = new float[w * h];
            var dy = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float mr, mg;
                    if (source == 0)
                    {
                        mr = (CloudAt(x, y, size, 5, seed) - 0.5f) * 256f;
                        mg = lightness ? mr : (CloudAt(x, y, size, 5, seed + 7919) - 0.5f) * 256f;
                    }
                    else
                    {
                        Color32 m;
                        if (source == 1) m = px[i];
                        else
                        {
                            int mx = tiled ? x % mw : Math.Min(mw - 1, (int)((x + 0.5f) * mw / w));
                            int my = tiled ? y % mh : Math.Min(mh - 1, (int)((y + 0.5f) * mh / h));
                            m = map[my * mw + mx];
                        }
                        float seen = m.a / 255f, r = m.r, g = m.g;
                        if (lightness) r = g = Luma(r, g, m.b);
                        mr = (r - 128f) * seen;
                        mg = (g - 128f) * seen;
                    }
                    dx[i] = mr * ax;
                    dy[i] = mg * ay;
                }
            Func<float, float, Vector2> from = (sx, sy) =>
            {
                int i = Mathf.Clamp((int)sy, 0, h - 1) * w + Mathf.Clamp((int)sx, 0, w - 1);
                float fx = sx + dx[i], fy = sy + dy[i];
                return wrap ? new Vector2(fx, fy) : new Vector2(Mathf.Clamp(fx, 0.5f, w - 0.5f), Mathf.Clamp(fy, 0.5f, h - 0.5f));
            };
            if (wrap) WarpWrapped(px, made, w, h, from);
            else Warp(px, made, w, h, from);
        }

        /// <summary>As Warp, but the layer taken as repeating past its edges, as a pattern's tile: nothing clear comes in.</summary>
        static void WarpWrapped(Color32[] px, Color32[] made, int w, int h, Func<float, float, Vector2> from)
        {
            float[] p = Premultiplied(px);
            var o = new float[p.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Vector2 s = from(x + 0.5f, y + 0.5f);
                    float sx = s.x - 0.5f, sy = s.y - 0.5f;
                    int x0 = (int)Math.Floor(sx), y0 = (int)Math.Floor(sy);
                    float fx = sx - x0, fy = sy - y0;
                    int i = (y * w + x) * 4, xa = WrapIndex(x0, w), xb = WrapIndex(x0 + 1, w), ya = WrapIndex(y0, h), yb = WrapIndex(y0 + 1, h);
                    Tap(p, w, h, xa, ya, (1f - fx) * (1f - fy), o, i);
                    Tap(p, w, h, xb, ya, fx * (1f - fy), o, i);
                    Tap(p, w, h, xa, yb, (1f - fx) * fy, o, i);
                    Tap(p, w, h, xb, yb, fx * fy, o, i);
                }
            Straight(o, made);
        }

        static int WrapIndex(int i, int n)
        {
            int m = i % n;
            return m < 0 ? m + n : m;
        }

        /// <summary>Ocean ripple, as a paint program's: the layer as seen through water's face, small waves at random (clouds of
        /// two sizes, as large as the ripple size) bending each point's place as their slope does there, as much as the
        /// magnitude; at the edges, the edge's own.</summary>
        static void OceanRipple(Color32[] px, Color32[] made, int w, int h, float size, float magnitude, int seed)
        {
            // (set beside a paint program's own example at its defaults: small waves some five points across, each point
            // moved two or three points, so that the picture's edges break into small pieces and its shapes hold)
            float feature = 2f + size * 0.35f, push = magnitude * 0.4f * feature;
            var wave = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) wave[y * w + x] = CloudAt(x, y, feature, 2, seed);
            Warp(px, made, w, h, (sx, sy) =>
            {
                int x = Mathf.Clamp((int)sx, 0, w - 1), y = Mathf.Clamp((int)sy, 0, h - 1);
                float gx = (wave[y * w + Math.Min(w - 1, x + 1)] - wave[y * w + Math.Max(0, x - 1)]) * 0.5f;
                float gy = (wave[Math.Min(h - 1, y + 1) * w + x] - wave[Math.Max(0, y - 1) * w + x]) * 0.5f;
                return new Vector2(Mathf.Clamp(sx + gx * push, 0.5f, w - 0.5f), Mathf.Clamp(sy + gy * push, 0.5f, h - 0.5f));
            });
        }

        /// <summary>Glass, as a paint program's: the layer as seen through a glass of blocks (each a low pyramid), a canvas's weave,
        /// frost or tiny lenses (domes), as large as the scaling, its face smoothed as set, each point's place bent as the glass
        /// slopes there, as much as the distortion (inverted, the other way); at the edges, the edge's own.</summary>
        static void Glass(Color32[] px, Color32[] made, int w, int h, float distortion, float smoothness, int kind, float scaling, bool inverted, int seed)
        {
            float sc = Mathf.Clamp(scaling, 50f, 200f) / 100f;
            float cell = kind == 0 ? 32f * sc : kind == 1 ? 6f * sc : kind == 2 ? 3.5f * sc : 12f * sc;
            var face = new float[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float t;
                    if (kind == 0 || kind == 3)
                    {
                        float u = (x + 0.5f) / cell, v = (y + 0.5f) / cell;
                        u -= (float)Math.Floor(u);
                        v -= (float)Math.Floor(v);
                        if (kind == 0) t = Math.Min(Math.Min(u, 1f - u), Math.Min(v, 1f - v)) * 2f;
                        else
                        {
                            float d2 = ((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 4f;
                            t = d2 < 1f ? (float)Math.Sqrt(1f - d2) : 0f;
                        }
                    }
                    else if (kind == 1)
                    {
                        // (a weave: threads across and down, over and under by turns)
                        float k = 2f * Mathf.PI / cell;
                        t = 0.5f + 0.5f * Mathf.Sin(x * k) * Mathf.Sin(y * k);
                    }
                    else t = CloudAt(x, y, cell, 2, seed);
                    face[(y * w + x) * 4] = t;
                }
            Gauss(face, w, h, kind == 2 ? 0.3f + smoothness * 0.2f : 0.4f + smoothness * 0.45f);
            // (the glass's slope measured over its whole face, so that the distortion sets how far the points move however
            // smooth the glass is: the smoother, the broader the bends, not the fainter. Frost set beside a paint program's own
            // example at its defaults, the points moving some four points; blocks each face a shift of its own)
            double sloped = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float gx = (face[(y * w + Math.Min(w - 1, x + 1)) * 4] - face[(y * w + Math.Max(0, x - 1)) * 4]) * 0.5f;
                    float gy = (face[(Math.Min(h - 1, y + 1) * w + x) * 4] - face[(Math.Max(0, y - 1) * w + x) * 4]) * 0.5f;
                    sloped += Math.Sqrt(gx * gx + gy * gy);
                }
            sloped /= Math.Max(1, w * h);
            float each = kind == 0 ? 0.9f : kind == 1 ? 0.5f : kind == 2 ? 0.83f : 0.7f;
            float push = sloped < 1e-5 ? 0f : (inverted ? -1f : 1f) * distortion * each / (float)sloped;
            Warp(px, made, w, h, (sx, sy) =>
            {
                int x = Mathf.Clamp((int)sx, 0, w - 1), y = Mathf.Clamp((int)sy, 0, h - 1);
                float gx = (face[(y * w + Math.Min(w - 1, x + 1)) * 4] - face[(y * w + Math.Max(0, x - 1)) * 4]) * 0.5f;
                float gy = (face[(Math.Min(h - 1, y + 1) * w + x) * 4] - face[(Math.Max(0, y - 1) * w + x) * 4]) * 0.5f;
                return new Vector2(Mathf.Clamp(sx + gx * push, 0.5f, w - 0.5f), Mathf.Clamp(sy + gy * push, 0.5f, h - 0.5f));
            });
        }

        /// <summary>Diffuse glow, as a paint program's: the layer as seen through a soft diffusing glass, a glow of the brush's
        /// second colour over its lightest parts and spread a little about them (the more the clear amount, the lighter a part
        /// must be to glow), as strong as the glow amount and speckled as grainy as set. How much is seen kept.</summary>
        static void DiffuseGlow(Color32[] px, Color32[] made, int w, int h, float grain, float glow, float clear, int seed)
        {
            int n = w * h;
            // (set beside a paint program's own example at its defaults: a light blue sky nine parts in ten the glow's colour, the
            // middle greys about half, the darkest untouched; the clear amount where the glow begins, the glow amount how fast it
            // grows from there)
            float c01 = Mathf.Clamp01(clear / 20f), from = c01 * c01 * 0.36f, slope = 1.9f * Mathf.Clamp(glow, 0f, 20f) / 10f;
            float g01 = Mathf.Clamp01(grain / 10f);
            // (each point's lightness the greater of its own and that blurred a little round it: so dark points beside light ones
            // glow a little, a thin haze about the light parts, and the middles of dark things not at all)
            var lit = new float[n * 4];
            for (int i = 0; i < n; i++) lit[i * 4] = Luma(px[i]) * (px[i].a / 255f);
            var round = (float[])lit.Clone();
            Gauss(round, w, h, 2.5f);
            Color c2 = Strokes.ink2;
            var rand = new System.Random(seed);
            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                // (the grain: holes in the glow, mostly shallow, a few deep, and none where nothing glows)
                float r = (float)rand.NextDouble();
                if (c.a == 0) { made[i] = c; continue; }
                float t = Mathf.Clamp01((Math.Max(lit[i * 4], round[i * 4]) - from) * slope);
                float k = (t * 0.65f + t * t * (3f - 2f * t) * 0.35f) * (1f - r * r * r * 0.6f * g01);
                made[i] = new Color32(Byte(Mathf.Lerp(c.r / 255f, c2.r, k)), Byte(Mathf.Lerp(c.g / 255f, c2.g, k)), Byte(Mathf.Lerp(c.b / 255f, c2.b, k)), c.a);
            }
        }

        /// <summary>The cells of a jittered grid, as a paint program's stained glass and craquelure cut them: a seed in each square
        /// of a grid as large as the size, each at a place of its own in it; for each point the seed nearest it (its cell) and
        /// how far it is from its cell's edge (the bisector with each other seed near, so that the edges are straight). Where
        /// bent, each point looked up as if moved by the bend across and down. The number of cells in `cells`.</summary>
        static void Cells(int w, int h, float size, int seed, int[] cellOf, float[] edge, float[] bendX, float[] bendY, out int cells)
        {
            size = Math.Max(2f, size);
            int nx = (int)Math.Ceiling(w / size) + 4, ny = (int)Math.Ceiling(h / size) + 4;
            cells = nx * ny;
            var sx = new float[cells];
            var sy = new float[cells];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    // (anywhere in its square but the very edges, so that the cells are of many sizes, as real ones)
                    sx[j * nx + i] = (i - 2 + 0.05f + 0.9f * Thrown(i, j, seed * 13 + 5)) * size;
                    sy[j * nx + i] = (j - 2 + 0.05f + 0.9f * Thrown(i, j, seed * 13 + 6)) * size;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int p = y * w + x;
                    float qx = x + 0.5f, qy = y + 0.5f;
                    if (bendX != null) { qx += bendX[p]; qy += bendY[p]; }
                    qx = Mathf.Clamp(qx, -size, w + size);
                    qy = Mathf.Clamp(qy, -size, h + size);
                    int gi = (int)Math.Floor(qx / size) + 2, gj = (int)Math.Floor(qy / size) + 2;
                    int j0 = Math.Max(0, gj - 2), j1 = Math.Min(ny - 1, gj + 2), i0 = Math.Max(0, gi - 2), i1 = Math.Min(nx - 1, gi + 2);
                    int best = j0 * nx + i0;
                    float bd = float.MaxValue;
                    for (int j = j0; j <= j1; j++)
                        for (int i = i0; i <= i1; i++)
                        {
                            int k = j * nx + i;
                            float dx = sx[k] - qx, dy = sy[k] - qy, d = dx * dx + dy * dy;
                            if (d < bd) { bd = d; best = k; }
                        }
                    float ax = sx[best], ay = sy[best], e = float.MaxValue;
                    for (int j = j0; j <= j1; j++)
                        for (int i = i0; i <= i1; i++)
                        {
                            int k = j * nx + i;
                            if (k == best) continue;
                            float ux = sx[k] - ax, uy = sy[k] - ay, ul = (float)Math.Sqrt(ux * ux + uy * uy);
                            if (ul < 1e-4f) continue;
                            // (how far the point is inside the line half way between the two seeds)
                            e = Math.Min(e, (((sx[k] + ax) * 0.5f - qx) * ux + ((sy[k] + ay) * 0.5f - qy) * uy) / ul);
                        }
                    cellOf[p] = best;
                    edge[p] = e;
                }
        }

        /// <summary>A colour's part lit or shaded: toward white as the shade is above naught, toward black as it is below.</summary>
        static float Shaded(float v, float shade) => shade >= 0f ? v + (1f - v) * shade : v * (1f + shade);

        /// <summary>Craquelure, as a paint program's: the layer as if painted on a plaster raised in relief, a fine net of cracks
        /// as far apart as the spacing, wandering as real cracks do and bent by the layer's light and dark so that they follow
        /// its shapes, as deep as set; the relief (the layer's own lightness, the cracks cut into it) lit from the top left, as
        /// bright as the brightness. How much is seen kept.</summary>
        static void Craquelure(Color32[] px, Color32[] made, int w, int h, float spacing, float depth, float brightness, int seed)
        {
            int n = w * h;
            float deep = depth / 10f;
            var lit = new float[n];
            var bendX = new float[n];
            var bendY = new float[n];
            for (int i = 0; i < n; i++)
            {
                lit[i] = Luma(px[i]) * (px[i].a / 255f);
                // (the cracks wandering, a quarter of their spacing either way, and shifted where the layer is lighter)
                int x = i % w, y = i / w;
                float follow = (lit[i] - 0.5f) * spacing * 0.6f;
                bendX[i] = follow + (CloudAt(x, y, spacing * 0.6f, 2, seed + 3) - 0.5f) * spacing * 0.5f;
                bendY[i] = follow + (CloudAt(x, y, spacing * 0.6f, 2, seed + 4) - 0.5f) * spacing * 0.5f;
            }
            var cellOf = new int[n];
            var edge = new float[n];
            Cells(w, h, spacing, seed, cellOf, edge, bendX, bendY, out int cells);
            float half = 0.3f + deep * 0.45f;
            var crack = new float[n];
            var height = new float[n * 4];
            for (int i = 0; i < n; i++)
            {
                crack[i] = Mathf.Clamp01(half + 0.5f - edge[i]);
                height[i * 4] = lit[i] * 1.2f - crack[i] * deep * 1.5f;
            }
            Gauss(height, w, h, 0.6f);
            float level = 0.4f + brightness * 0.065f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Color32 c = px[i];
                    if (c.a == 0) { made[i] = c; continue; }
                    float hx = (height[(y * w + Math.Min(w - 1, x + 1)) * 4] - height[(y * w + Math.Max(0, x - 1)) * 4]) * 0.5f;
                    float hy = (height[(Math.Min(h - 1, y + 1) * w + x) * 4] - height[(Math.Max(0, y - 1) * w + x) * 4]) * 0.5f;
                    // (lit from the top left: a face rising toward the right or down faces the light)
                    float shade = Mathf.Clamp((hx + hy) * 0.7071f * 2f, -0.45f, 0.45f);
                    float dark = level * (1f - crack[i] * (0.25f + deep * 0.45f));
                    made[i] = new Color32(Byte(Shaded(c.r / 255f * dark, shade)), Byte(Shaded(c.g / 255f * dark, shade)),
                        Byte(Shaded(c.b / 255f * dark, shade)), c.a);
                }
        }

        /// <summary>Grain, as a paint program's: one of ten kinds over the layer: regular, soft, sprinkles (of the brush's second
        /// colour), clumped, contrasty, enlarged, stippled (dots of its own colours on the second colour), across, down or
        /// specks; as strong as the intensity, the layer as stark as the contrast. How much is seen kept.</summary>
        static void Grain(Color32[] px, Color32[] made, int w, int h, float intensity, float contrast, int kind, int seed)
        {
            int n = w * h;
            float k = intensity / 100f, gain = (float)Math.Pow(2.0, (contrast - 50f) / 50f) * (kind == 4 ? 1.6f : 1f);
            var g = new float[n * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // (across and down: streaks along the rows or the columns; the rest a grain point by point)
                    float t = kind == 7 ? Smooth(x * 0.08f, y, seed) : kind == 8 ? Smooth(x, y * 0.08f, seed) : Thrown(x, y, seed);
                    g[(y * w + x) * 4] = t * 2f - 1f;
                }
            // (soft, clumped and enlarged: the grain smoothed, then made as strong again as it was)
            float sigma = kind == 1 ? 0.8f : kind == 3 ? 1.2f : kind == 5 ? 2f : 0f;
            if (sigma > 0f)
            {
                Gauss(g, w, h, sigma);
                double sum = 0;
                for (int i = 0; i < n; i++) sum += Math.Abs(g[i * 4]);
                float back = sum > 1e-9 ? (float)(0.5 * n / sum) : 0f;
                for (int i = 0; i < n; i++) g[i * 4] *= back;
            }
            Color c2 = Strokes.ink2;
            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                if (c.a == 0) { made[i] = c; continue; }
                float r = c.r / 255f, gr = c.g / 255f, b = c.b / 255f, t = g[i * 4], u = t * 0.5f + 0.5f;
                if (kind == 2)
                {
                    // (sprinkles: a few points of the second colour, the more the stronger)
                    float s = u > 1f - k * 0.25f ? 1f : 0f;
                    r = Mathf.Lerp(r, c2.r, s); gr = Mathf.Lerp(gr, c2.g, s); b = Mathf.Lerp(b, c2.b, s);
                }
                else if (kind == 6)
                {
                    // (stippled: dots of the layer's own colours, the more where it is dark, on the second colour)
                    bool dot = u < (1f - Luma(c)) * (0.4f + k * 0.6f) + 0.1f;
                    float s = dot ? 0f : Math.Min(1f, 0.3f + k);
                    r = Mathf.Lerp(r, c2.r, s); gr = Mathf.Lerp(gr, c2.g, s); b = Mathf.Lerp(b, c2.b, s);
                }
                else if (kind == 9)
                {
                    // (specks: a few points darkened)
                    float s = u < k * 0.3f ? 0.6f : 0f;
                    r *= 1f - s; gr *= 1f - s; b *= 1f - s;
                }
                else
                {
                    float d = t * k * 0.5f;
                    r += d; gr += d; b += d;
                }
                // (the contrast, about a middle grey)
                made[i] = new Color32(Byte(0.5f + (r - 0.5f) * gain), Byte(0.5f + (gr - 0.5f) * gain), Byte(0.5f + (b - 0.5f) * gain), c.a);
            }
        }

        /// <summary>Mosaic tiles, as a paint program's: the layer as if made of small square tiles as large as the tile size,
        /// each a little out of its place in the grid, turned a little, a little smaller or larger and a shade of its own, their
        /// edges bevelled (lit from the top left), with grout between them as wide as set, dark or, the more the lighten
        /// grout, light. How much is seen kept.</summary>
        static void MosaicTiles(Color32[] px, Color32[] made, int w, int h, float size, float grout, float lighten, int seed)
        {
            float half = grout * 0.5f, bevel = Math.Max(1f, size * 0.15f), light = Mathf.Clamp01(lighten / 10f);
            // (each tile's middle, turn and half side, for the tiles over the layer and one more each way round it)
            int nx = (int)Math.Ceiling(w / size) + 2, ny = (int)Math.Ceiling(h / size) + 2, tiles = nx * ny;
            var ox = new float[tiles];
            var oy = new float[tiles];
            var cs = new float[tiles];
            var sn = new float[tiles];
            var ext = new float[tiles];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    ox[k] = (i - 0.5f + (Thrown(i, j, seed) - 0.5f) * 0.16f) * size;
                    oy[k] = (j - 0.5f + (Thrown(i, j, seed + 1) - 0.5f) * 0.16f) * size;
                    float turn = (Thrown(i, j, seed + 2) - 0.5f) * 0.2f;
                    cs[k] = (float)Math.Cos(turn);
                    sn[k] = (float)Math.Sin(turn);
                    ext[k] = size * (0.5f - Thrown(i, j, seed + 3) * 0.06f) - half;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int p = y * w + x;
                    Color32 c = px[p];
                    if (c.a == 0) { made[p] = c; continue; }
                    float fx = x + 0.5f, fy = y + 0.5f;
                    int ci = (int)Math.Floor(fx / size) + 1, cj = (int)Math.Floor(fy / size) + 1;
                    // (the tile the point is furthest inside of, of its own and the eight round it, and how near its edge)
                    float inside = float.MinValue, shade = 0f;
                    int which = cj * nx + ci;
                    for (int j = Math.Max(0, cj - 1); j <= Math.Min(ny - 1, cj + 1); j++)
                        for (int i = Math.Max(0, ci - 1); i <= Math.Min(nx - 1, ci + 1); i++)
                        {
                            int k = j * nx + i;
                            float dx = fx - ox[k], dy = fy - oy[k];
                            float lx = dx * cs[k] + dy * sn[k], ly = dy * cs[k] - dx * sn[k];
                            float inX = ext[k] - Math.Abs(lx), inY = ext[k] - Math.Abs(ly), inn = Math.Min(inX, inY);
                            if (inn <= inside) continue;
                            inside = inn;
                            which = k;
                            // (the bevel: the top and left sides lit, the bottom and right in shade)
                            float side = inX < inY ? (lx < 0f ? 1f : -1f) : (ly < 0f ? 1f : -1f);
                            shade = 0.22f * side * Mathf.Clamp01(1f - inn / bevel);
                        }
                    float onGrout = Mathf.Clamp01(0.5f - inside);
                    float tint = 1f + (Thrown(which, 3, seed + 4) - 0.5f) * 0.12f;
                    float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f;
                    float tr = Shaded(Mathf.Clamp01(r * tint), shade), tg = Shaded(Mathf.Clamp01(g * tint), shade), tb = Shaded(Mathf.Clamp01(b * tint), shade);
                    float gr = Mathf.Lerp(r * 0.25f, r + (1f - r) * 0.6f, light), gg = Mathf.Lerp(g * 0.25f, g + (1f - g) * 0.6f, light);
                    float gb = Mathf.Lerp(b * 0.25f, b + (1f - b) * 0.6f, light);
                    made[p] = new Color32(Byte(Mathf.Lerp(tr, gr, onGrout)), Byte(Mathf.Lerp(tg, gg, onGrout)), Byte(Mathf.Lerp(tb, gb, onGrout)), c.a);
                }
        }

        /// <summary>Patchwork, as a paint program's: the layer in squares as large as set, each filled with the colour most of it
        /// has, raised or sunk at random as much as the relief, lit from the top left. How much is seen kept.</summary>
        static void Patchwork(Color32[] px, Color32[] made, int w, int h, float squareSize, float relief, int seed)
        {
            int cell = 3 + (int)Math.Round(1.6f * squareSize);
            var keys = new int[cell * cell];
            for (int y0 = 0; y0 < h; y0 += cell)
                for (int x0 = 0; x0 < w; x0 += cell)
                {
                    int x1 = Math.Min(w, x0 + cell), y1 = Math.Min(h, y0 + cell), m = 0;
                    // (its colours told apart by their first four bits of red, green and blue; the commonest's mean is the square's)
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            Color32 c = px[y * w + x];
                            if (c.a > 0) keys[m++] = (c.r >> 4) << 8 | (c.g >> 4) << 4 | (c.b >> 4);
                        }
                    if (m == 0)
                    {
                        for (int y = y0; y < y1; y++)
                            for (int x = x0; x < x1; x++) made[y * w + x] = px[y * w + x];
                        continue;
                    }
                    Array.Sort(keys, 0, m);
                    int best = keys[0], bestRun = 0, run = 0;
                    for (int q = 0; q < m; q++)
                    {
                        run = q > 0 && keys[q] == keys[q - 1] ? run + 1 : 1;
                        if (run > bestRun) { bestRun = run; best = keys[q]; }
                    }
                    float r = 0f, g = 0f, b = 0f;
                    int count = 0;
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            Color32 c = px[y * w + x];
                            if (c.a == 0 || ((c.r >> 4) << 8 | (c.g >> 4) << 4 | (c.b >> 4)) != best) continue;
                            r += c.r; g += c.g; b += c.b; count++;
                        }
                    r /= count * 255f; g /= count * 255f; b /= count * 255f;
                    float lift = (Thrown(x0 / cell, y0 / cell, seed) * 2f - 1f) * relief / 25f;
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            int i = y * w + x;
                            Color32 c = px[i];
                            if (c.a == 0) { made[i] = c; continue; }
                            // (raised, its top and left sides lit and its bottom and right in shade; sunk, the other way)
                            float shade = x == x0 || y == y0 ? 0.6f * lift : x == x1 - 1 || y == y1 - 1 ? -0.6f * lift : 0.15f * lift;
                            made[i] = new Color32(Byte(Shaded(r, shade)), Byte(Shaded(g, shade)), Byte(Shaded(b, shade)), c.a);
                        }
                }
        }

        /// <summary>Stained glass, as a paint program's: the layer cut into cells of one colour each (the colour most of each has),
        /// as large as the cell size, outlined in lead of the brush's colour as thick as the border, and lit from behind in the
        /// middle as much as the light intensity. How much is seen kept.</summary>
        static void StainedGlass(Color32[] px, Color32[] made, int w, int h, float size, float border, float light, int seed)
        {
            int n = w * h;
            var cellOf = new int[n];
            var edge = new float[n];
            Cells(w, h, size * 2f, seed, cellOf, edge, null, null, out int cells);
            // (each cell's colour the one most of it has, as real glass is of one colour: its points told apart by their first
            // four bits of red, green and blue, the commonest's mean taken, so that a cell across two colours is one of them)
            var tally = new Dictionary<long, float[]>();
            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                if (c.a == 0) continue;
                long key = (long)cellOf[i] << 12 | (long)((c.r >> 4) << 8 | (c.g >> 4) << 4 | (c.b >> 4));
                if (!tally.TryGetValue(key, out float[] t)) tally[key] = t = new float[4];
                t[0] += c.r; t[1] += c.g; t[2] += c.b; t[3] += 1f;
            }
            var sum = new float[cells * 4];
            foreach (var kv in tally)
            {
                int k = (int)(kv.Key >> 12) * 4;
                if (kv.Value[3] <= sum[k + 3]) continue;
                sum[k] = kv.Value[0]; sum[k + 1] = kv.Value[1]; sum[k + 2] = kv.Value[2]; sum[k + 3] = kv.Value[3];
            }
            Color lead = Strokes.ink;
            float half = border * 0.375f, cx = w * 0.5f, cy = h * 0.5f, far = (float)Math.Sqrt(cx * cx + cy * cy);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Color32 c = px[i];
                    if (c.a == 0) { made[i] = c; continue; }
                    int k = cellOf[i] * 4;
                    float a = Math.Max(1f, sum[k + 3]) * 255f;
                    float r = sum[k] / a, g = sum[k + 1] / a, b = sum[k + 2] / a;
                    // (the light behind the glass, the brightest in the middle)
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, f = Math.Max(0f, 1f - (float)Math.Sqrt(dx * dx + dy * dy) / far);
                    float lift = light * 0.05f * f * f;
                    r += (1f - r) * lift; g += (1f - g) * lift; b += (1f - b) * lift;
                    float leaded = Mathf.Clamp01(half + 0.5f - edge[i]);
                    made[i] = new Color32(Byte(Mathf.Lerp(r, lead.r, leaded)), Byte(Mathf.Lerp(g, lead.g, leaded)), Byte(Mathf.Lerp(b, lead.b, leaded)), c.a);
                }
        }

        /// <summary>Texturizer, as a paint program's: the layer as if painted on canvas, brick, burlap or sandstone, as large as the
        /// scaling, raised as much as the relief and lit from the side set (inverted, its high and low swapped). How much is
        /// seen kept.</summary>
        static void Texturizer(Color32[] px, Color32[] made, int w, int h, int kind, float scaling, float relief, int light, bool inverted, int seed)
        {
            float sc = scaling / 100f;
            var face = new float[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) face[(y * w + x) * 4] = TextureAt(kind, x, y, sc, seed);
            Gauss(face, w, h, 0.7f);
            // (the way to the light: from the top left round to the left)
            float[] lxs = { -0.7071f, 0f, 0.7071f, 1f, 0.7071f, 0f, -0.7071f, -1f }, lys = { -0.7071f, -1f, -0.7071f, 0f, 0.7071f, 1f, 0.7071f, 0f };
            float lx = lxs[light], ly = lys[light], k = relief * 0.12f * (inverted ? -1f : 1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Color32 c = px[i];
                    if (c.a == 0) { made[i] = c; continue; }
                    float hx = (face[(y * w + Math.Min(w - 1, x + 1)) * 4] - face[(y * w + Math.Max(0, x - 1)) * 4]) * 0.5f;
                    float hy = (face[(Math.Min(h - 1, y + 1) * w + x) * 4] - face[(Math.Max(0, y - 1) * w + x) * 4]) * 0.5f;
                    // (lit as a real face is, by a light 45 degrees up on the side set: a flat face as it was, one toward the
                    // light lighter, one away darker, any slope a little darker; the low parts in shade, the more the relief)
                    float nx = -hx * k, ny = -hy * k, low = Mathf.Clamp01(inverted ? face[i * 4] : 1f - face[i * 4]);
                    float lit = (nx * lx + ny * ly + 1f) / (float)Math.Sqrt(nx * nx + ny * ny + 1f);
                    float shade = Mathf.Clamp(lit - 1f - low * relief * 0.02f, -0.8f, 0.8f);
                    made[i] = new Color32(Byte(Shaded(c.r / 255f, shade)), Byte(Shaded(c.g / 255f, shade)), Byte(Shaded(c.b / 255f, shade)), c.a);
                }
        }

        /// <summary>The texturizer's faces, each from naught to one: canvas (a fine weave), brick (rows of bricks, each half a brick
        /// along from the last, the mortar sunk between), burlap (a coarse weave of uneven threads) or sandstone (lumps and a
        /// grain).</summary>
        static float TextureAt(int kind, int x, int y, float sc, int seed)
        {
            switch (kind)
            {
                case 1:
                {
                    // (as a real brick: three times as long as it is high, the mortar a sixth of its height)
                    float bw = 40f * sc, bh = 13f * sc, mortar = 2.5f * sc;
                    float fy = y + 0.5f, row = (float)Math.Floor(fy / bh);
                    float fx = x + 0.5f + (((int)row & 1) == 1 ? bw * 0.5f : 0f);
                    float ex = fx - (float)Math.Floor(fx / bw) * bw, ey = fy - row * bh;
                    float e = Math.Min(Math.Min(ex, bw - ex), Math.Min(ey, bh - ey));
                    return Mathf.SmoothStep(0f, 1f, (e - mortar * 0.5f) / Math.Max(0.5f, mortar * 0.5f)) * (0.9f + 0.1f * Thrown(x, y, seed * 7 + 41));
                }
                case 2:
                {
                    // (burlap: a coarse open weave, holes between the threads, the threads hairy)
                    float wv = Weave(x, y, 10f * sc, 0.32f, seed * 7 + 43);
                    return wv <= 0f ? 0f : Mathf.Clamp01(wv + (Smooth(x / (2f * sc), y / (2f * sc), seed * 7 + 44) - 0.5f) * 0.3f);
                }
                case 3:
                    return Mathf.Clamp01(CloudAt(x, y, 5f * sc, 3, seed * 7 + 47) * 0.8f + Thrown(x, y, seed * 7 + 53) * 0.2f);
                default:
                    // (canvas: a fine tight weave, the threads all but touching)
                    return Mathf.Clamp01(Weave(x, y, 5f * sc, 0.44f, seed * 7 + 59) + (Thrown(x, y, seed * 7 + 61) - 0.5f) * 0.08f);
            }
        }

        /// <summary>A plain weave as fine as the period: threads across and down, each as wide as the part of the period set
        /// (a little more or less, thread by thread), round, over and under each other in turn; naught in the holes between.
        /// </summary>
        static float Weave(int x, int y, float period, float half, int seed)
        {
            float u = (x + 0.5f) / period, v = (y + 0.5f) / period;
            int iu = (int)Math.Floor(u + 0.5f), iv = (int)Math.Floor(v + 0.5f);
            float du = u - iu, dv = v - iv;
            float hu = half * (0.85f + 0.3f * Thrown(iu, 7, seed)), hv = half * (0.85f + 0.3f * Thrown(7, iv, seed + 1));
            float down = (float)Math.Pow(Math.Cos(Math.PI / 2 * Math.Min(1f, Math.Abs(du) / hu)), 0.6);
            float across = (float)Math.Pow(Math.Cos(Math.PI / 2 * Math.Min(1f, Math.Abs(dv) / hv)), 0.6);
            // (where the two cross, the one across over the one down as their numbers add to an even number, under it as odd;
            // each rising over and sinking under as it goes, and twisted: fine slanted ridges along it, three to a period)
            float over = ((iu + iv) & 1) == 0 ? 0.4f : -0.4f;
            float twistAcross = 0.12f * (float)Math.Cos(2.0 * Math.PI * (3f * u + 1.5f * dv)), twistDown = 0.12f * (float)Math.Cos(2.0 * Math.PI * (3f * v + 1.5f * du));
            return Math.Max(across * (0.6f + over * (float)Math.Cos(Math.PI * du) + twistAcross), down * (0.6f - over * (float)Math.Cos(Math.PI * dv) + twistDown));
        }

        /// <summary>Where a stroke goes and its colour, given its middle: its direction (a step of one point, across and down)
        /// and its colour (premultiplied); it returns how much of the stroke is laid (0 for none there, 1 for all).</summary>
        delegate float StrokeLook(float cx, float cy, ref float dx, ref float dy, float[] colour);

        /// <summary>Straight strokes painted over a picture (premultiplied, four floats a point, the top row first, painted in
        /// place), as a paint program's brush stroke filters paint them: each `length` long (its ends round) and `width` wide,
        /// soft at its sides as `soft` says (0 crisp, 1 soft across its whole width), at the places of a jittered grid so that
        /// each point is under about `cover` of them, painted in an order at random so that none lies under all the others.
        /// Where each goes, its colour and how much of it is laid come from `look`.</summary>
        static void PaintStrokes(float[] canvas, int w, int h, float length, float width, float cover, float soft, int seed, StrokeLook look)
        {
            float cell = Math.Max(1f, (float)Math.Sqrt(Math.Max(1f, length) * width / Math.Max(0.1f, cover)));
            int nx = (int)Math.Ceiling(w / cell), ny = (int)Math.Ceiling(h / cell), n = nx * ny;
            var order = new int[n];
            for (int k = 0; k < n; k++) order[k] = k;
            var rand = new System.Random(seed);
            for (int k = n - 1; k > 0; k--) { int j = rand.Next(k + 1); int t = order[k]; order[k] = order[j]; order[j] = t; }
            var col = new float[4];
            float half = width * 0.5f, reach = Math.Max(0f, length * 0.5f - half), ramp = 0.6f + Mathf.Clamp01(soft) * width;
            for (int q = 0; q < n; q++)
            {
                int k = order[q], gx = k % nx, gy = k / nx;
                float cx = (gx + Thrown(gx, gy, seed * 5 + 1)) * cell, cy = (gy + Thrown(gx, gy, seed * 5 + 2)) * cell;
                float dx = 1f, dy = 0f;
                float laid = look(cx, cy, ref dx, ref dy, col);
                if (laid <= 0f) continue;
                float ex = Math.Abs(dx) * reach + half + ramp, ey = Math.Abs(dy) * reach + half + ramp;
                int x0 = Math.Max(0, (int)Math.Floor(cx - ex)), x1 = Math.Min(w - 1, (int)Math.Ceiling(cx + ex));
                int y0 = Math.Max(0, (int)Math.Floor(cy - ey)), y1 = Math.Min(h - 1, (int)Math.Ceiling(cy + ey));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        // (how far the point is from the stroke's middle line, its ends round; its share of the stroke falling
                        // from all to none across the ramp at the stroke's side)
                        float ux = x + 0.5f - cx, uy = y + 0.5f - cy;
                        float along = Math.Max(0f, Math.Abs(ux * dx + uy * dy) - reach), across = ux * dy - uy * dx;
                        float cov = Mathf.Clamp01((half - (float)Math.Sqrt(along * along + across * across)) / ramp + 0.5f) * laid;
                        if (cov <= 0f) continue;
                        int o = (y * w + x) * 4;
                        canvas[o] += (col[0] - canvas[o]) * cov;
                        canvas[o + 1] += (col[1] - canvas[o + 1]) * cov;
                        canvas[o + 2] += (col[2] - canvas[o + 2]) * cov;
                        canvas[o + 3] += (col[3] - canvas[o + 3]) * cov;
                    }
            }
        }

        /// <summary>The mean colour of a picture (premultiplied, four floats a point) along a line `length` long through (cx,
        /// cy) in the direction (dx, dy), the points past the edges left out; and, if asked, the darkest of those seen there
        /// (the mean where none is).</summary>
        static void MeanAlong(float[] p, int w, int h, float cx, float cy, float dx, float dy, float length, float[] col, float[] darkest = null)
        {
            int n = Math.Max(1, (int)Math.Round(length));
            float r = 0f, g = 0f, b = 0f, a = 0f, least = float.MaxValue;
            int count = 0, darkAt = -1;
            for (int s = 0; s < n; s++)
            {
                float t = s - (n - 1) * 0.5f;
                int x = (int)Math.Floor(cx + dx * t), y = (int)Math.Floor(cy + dy * t);
                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                int o = (y * w + x) * 4;
                r += p[o]; g += p[o + 1]; b += p[o + 2]; a += p[o + 3];
                count++;
                if (darkest != null && p[o + 3] > 0.5f)
                {
                    float l = (0.2126f * p[o] + 0.7152f * p[o + 1] + 0.0722f * p[o + 2]) / p[o + 3];
                    if (l < least) { least = l; darkAt = o; }
                }
            }
            if (count == 0)
            {
                int o = (Mathf.Clamp((int)cy, 0, h - 1) * w + Mathf.Clamp((int)cx, 0, w - 1)) * 4;
                r = p[o]; g = p[o + 1]; b = p[o + 2]; a = p[o + 3];
                count = 1;
            }
            col[0] = r / count; col[1] = g / count; col[2] = b / count; col[3] = a / count;
            if (darkest == null) return;
            for (int c = 0; c < 4; c++) darkest[c] = darkAt >= 0 ? p[darkAt + c] : col[c];
        }

        /// <summary>A premultiplied colour made lighter (v above naught) or darker (below) by that share of itself and a little
        /// besides, so that dark colours show it too; kept within what is seen of it.</summary>
        static void Vary(float[] col, float v)
        {
            float a = col[3];
            for (int c = 0; c < 3; c++) col[c] = Mathf.Clamp(col[c] * (1f + v) + v * 0.3f * a, 0f, a);
        }

        /// <summary>A picture (premultiplied, four floats a point) made crisper: each colour moved away from its blur a point
        /// round, by the amount; kept within what is seen.</summary>
        static void Crisp(float[] p, int w, int h, float amount)
        {
            if (amount <= 0f) return;
            var blur = (float[])p.Clone();
            Gauss(blur, w, h, 1f);
            for (int o = 0; o < p.Length; o += 4)
            {
                float a = p[o + 3];
                for (int c = 0; c < 3; c++) p[o + c] = Mathf.Clamp(p[o + c] + (p[o + c] - blur[o + c]) * amount, 0f, a);
            }
        }

        /// <summary>A brush stroke filter's picture (premultiplied, four floats a point) made the layer's again: each point's
        /// colour that of the picture and how much is seen of it as it was, for the strokes change colours, never the shape;
        /// clear points left as they were.</summary>
        static void Kept(float[] p, Color32[] px, Color32[] made)
        {
            for (int i = 0, o = 0; i < made.Length; i++, o += 4)
            {
                Color32 c = px[i];
                float a = p[o + 3];
                if (c.a == 0 || a <= 0.5f / 255f) { made[i] = c; continue; }
                made[i] = new Color32(Byte(p[o] / a), Byte(p[o + 1] / a), Byte(p[o + 2] / a), c.a);
            }
        }

        /// <summary>The lightness of the colour at a stroke's middle (as seen through how much of it is: 0 where clear).</summary>
        static float LightAt(float[] p, int w, int h, float cx, float cy)
        {
            int o = (Mathf.Clamp((int)cy, 0, h - 1) * w + Mathf.Clamp((int)cx, 0, w - 1)) * 4;
            float a = p[o + 3];
            return a > 0.002f ? (0.2126f * p[o] + 0.7152f * p[o + 1] + 0.0722f * p[o + 2]) / a : 0f;
        }

        /// <summary>Accented edges: the layer smoothed a little as the smoothness says, then its edges (the slope of each of
        /// its colours, and of how much is seen, so that a shape's outline on clear counts) widened as the edge width and each
        /// colour drawn over toward white (chalk) by its edge (mostly the strongest of the three) the higher the edge brightness
        /// from 25, toward black (ink) the lower; so the accents keep a little of the tint of the colours whose edges they are,
        /// as in a paint program's own example.</summary>
        static void AccentedEdges(Color32[] px, Color32[] made, int w, int h, float width, float brightness, float smooth)
        {
            int n = w * h;
            float[] p = Premultiplied(px);
            Gauss(p, w, h, (smooth - 1f) * 0.1f);
            var e = new float[n * 4];
            var slope = new float[4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    for (int c = 0; c < 4; c++)
                    {
                        float tl = P(p, w, h, x - 1, y - 1, c), t = P(p, w, h, x, y - 1, c), tr = P(p, w, h, x + 1, y - 1, c);
                        float l = P(p, w, h, x - 1, y, c), r = P(p, w, h, x + 1, y, c);
                        float bl = P(p, w, h, x - 1, y + 1, c), b = P(p, w, h, x, y + 1, c), br = P(p, w, h, x + 1, y + 1, c);
                        float gx = (tr + 2f * r + br) - (tl + 2f * l + bl), gy = (bl + 2f * b + br) - (tl + 2f * t + tr);
                        slope[c] = (float)Math.Sqrt(gx * gx + gy * gy) * 0.25f;
                    }
                    int o = (y * w + x) * 4;
                    float rgb = Math.Max(slope[0], Math.Max(slope[1], slope[2]));
                    for (int c = 0; c < 3; c++) e[o + c] = Math.Max(0.4f * slope[c] + 0.6f * rgb, slope[3]);
                }
            Spread(e, w, h, (width - 1f) * 0.5f);
            Gauss(e, w, h, 0.5f);
            float toward = Mathf.Clamp((brightness - 25f) / 20f, -1f, 1f), most = Math.Abs(toward);
            var v = new float[3];
            for (int i = 0, o = 0; i < n; i++, o += 4)
            {
                float a = p[o + 3];
                if (px[i].a == 0 || a <= 0.5f / 255f) { made[i] = px[i]; continue; }
                for (int c = 0; c < 3; c++)
                {
                    float k = Mathf.Clamp01(e[o + c] * 2.6f) * most, s = Mathf.Clamp01(p[o + c] / a);
                    v[c] = toward >= 0f ? s + (1f - s) * k : s * (1f - k);
                }
                made[i] = new Color32(Byte(v[0]), Byte(v[1]), Byte(v[2]), px[i].a);
            }
        }

        /// <summary>Angled strokes: the layer painted again in fine diagonal strokes of its own colours (each the mean along a
        /// third of it, a shade of its own), those whose middle is at least as light as the line the direction balance sets
        /// going down to the right and the darker ones up to the right; as long as the stroke length, as crisp as the
        /// sharpness.</summary>
        static void AngledStrokes(Color32[] px, Color32[] made, int w, int h, float balance, float length, float sharpness, int seed)
        {
            float[] p = Premultiplied(px);
            var canvas = (float[])p.Clone();
            float line = 1f - Mathf.Clamp01(balance / 100f), s01 = Mathf.Clamp01(sharpness / 10f), swing = 0.02f + 0.04f * s01;
            bool none = balance <= 0f;
            PaintStrokes(canvas, w, h, length, 1f, 3f, 0.6f - 0.5f * s01, seed, (float cx, float cy, ref float dx, ref float dy, float[] col) =>
            {
                bool light = !none && LightAt(p, w, h, cx, cy) >= line;
                dx = 0.7071f; dy = light ? 0.7071f : -0.7071f;
                MeanAlong(p, w, h, cx, cy, dx, dy, length / 4f, col);
                Vary(col, (Thrown((int)(cx * 7f), (int)(cy * 7f), seed * 3 + 7) - 0.5f) * 2f * swing);
                return 1f;
            });
            Crisp(canvas, w, h, 0.2f + 0.6f * s01);
            Kept(canvas, px, made);
        }

        /// <summary>Crosshatch: fine strokes a point wide both ways on the diagonals over the layer, as if hatched in pencil,
        /// each the mean of the layer along half of it (so its details are kept and its edges roughened: the means along the
        /// two diagonals differ where it has detail, and that is the hatching, made plain by crisping it the more the
        /// sharper) and a shade of its own at random; as long as the stroke
        /// length, as crisp as the sharpness, laid over as many times as the strength.</summary>
        static void Crosshatch(Color32[] px, Color32[] made, int w, int h, float length, float sharpness, int strength, int seed)
        {
            float[] p = Premultiplied(px);
            var canvas = (float[])p.Clone();
            float s01 = Mathf.Clamp01(sharpness / 20f), swing = 0.04f + 0.08f * s01;
            for (int pass = 0; pass < strength; pass++)
            {
                float[] under = pass == 0 ? p : (float[])canvas.Clone();
                int ps = seed * 7 + pass * 101;
                PaintStrokes(canvas, w, h, length, 1f, 2f, 0.3f - 0.3f * s01, ps, (float cx, float cy, ref float dx, ref float dy, float[] col) =>
                {
                    int gx = (int)(cx * 5f), gy = (int)(cy * 5f);
                    bool up = Thrown(gx, gy, ps + 1) < 0.5f;
                    dx = 0.7071f; dy = up ? -0.7071f : 0.7071f;
                    MeanAlong(under, w, h, cx, cy, dx, dy, length * 0.5f, col);
                    float v = (Thrown(gx, gy, ps + 2) - 0.5f) * 2f * swing, a = col[3];
                    for (int c = 0; c < 3; c++)
                    {
                        float vc = v + (Thrown(gx + c * 7919, gy, ps + 3) - 0.5f) * 0.5f * swing;
                        col[c] = Mathf.Clamp(col[c] * (1f + vc) + vc * 0.3f * a, 0f, a);
                    }
                    return 1f;
                });
            }
            Crisp(canvas, w, h, 3f + 4f * s01);
            Kept(canvas, px, made);
        }

        /// <summary>Dark strokes: each point darker than the line the balance sets made nearer black, steeply (most of the
        /// darks near black, as far as the black intensity says; tones near the line kept), and each lighter one nearer white
        /// the lighter (as far as the white intensity); then the light parts painted over in long strokes down to the right,
        /// lighter, and the dark parts in short, tight, darker strokes up to the right.</summary>
        static void DarkStrokes(Color32[] px, Color32[] made, int w, int h, float balance, float black, float white, int seed)
        {
            int n = w * h;
            float[] p = Premultiplied(px);
            float line = Mathf.Clamp(balance / 10f, 0.02f, 0.98f), kb = Mathf.Clamp01(black / 10f), kw = Mathf.Clamp01(white / 10f);
            var lit = new float[n];
            var canvas = new float[n * 4];
            for (int i = 0, o = 0; i < n; i++, o += 4)
            {
                float a = p[o + 3];
                float t = a > 0.002f ? (0.2126f * p[o] + 0.7152f * p[o + 1] + 0.0722f * p[o + 2]) / a : 0f;
                lit[i] = t;
                canvas[o + 3] = a;
                if (t < line)
                {
                    float keep = (float)Math.Pow(Math.Max(1e-4f, t / line), kb * 6f);
                    for (int c = 0; c < 3; c++) canvas[o + c] = p[o + c] * keep;
                }
                else
                {
                    float lift = kw * 0.6f * (float)Math.Sqrt((t - line) / (1f - line));
                    for (int c = 0; c < 3; c++) canvas[o + c] = p[o + c] + (a - p[o + c]) * lift;
                }
            }
            var under = (float[])canvas.Clone();
            PaintStrokes(canvas, w, h, 16f, 1.6f, 2.5f, 0.3f, seed, (float cx, float cy, ref float dx, ref float dy, float[] col) =>
            {
                if (lit[Mathf.Clamp((int)cy, 0, h - 1) * w + Mathf.Clamp((int)cx, 0, w - 1)] < line) return 0f;
                dx = 0.7071f; dy = 0.7071f;
                MeanAlong(under, w, h, cx, cy, dx, dy, 5f, col);
                float r = Thrown((int)(cx * 7f), (int)(cy * 7f), seed * 3 + 5), a = col[3];
                for (int c = 0; c < 3; c++) col[c] += (a - col[c]) * kw * 0.2f * r;
                return 1f;
            });
            PaintStrokes(canvas, w, h, 6f, 1.4f, 2.5f, 0.2f, seed + 31, (float cx, float cy, ref float dx, ref float dy, float[] col) =>
            {
                if (lit[Mathf.Clamp((int)cy, 0, h - 1) * w + Mathf.Clamp((int)cx, 0, w - 1)] >= line) return 0f;
                dx = 0.7071f; dy = -0.7071f;
                MeanAlong(under, w, h, cx, cy, dx, dy, 3f, col);
                float r = Thrown((int)(cx * 7f), (int)(cy * 7f), seed * 3 + 6);
                for (int c = 0; c < 3; c++) col[c] *= 1f - kb * 0.3f * r;
                return 1f;
            });
            Kept(canvas, px, made);
        }

        /// <summary>Ink outlines: the layer's own fine detail (each colour less its blur a point or so round) drawn over again
        /// darker in ink where darker than round it, as the dark intensity says (the darks made darker besides), and lighter
        /// where lighter, as the light intensity; then short fine strokes up to the right over it, as long as the stroke
        /// length: as if drawn with a pen.</summary>
        static void InkOutlines(Color32[] px, Color32[] made, int w, int h, float length, float dark, float light, int seed)
        {
            int n = w * h;
            float[] p = Premultiplied(px);
            float kd = Mathf.Clamp01(dark / 50f), kl = Mathf.Clamp01(light / 50f);
            var blur = (float[])p.Clone();
            Gauss(blur, w, h, 1.2f);
            var canvas = new float[n * 4];
            for (int i = 0, o = 0; i < n; i++, o += 4)
            {
                float a = p[o + 3], ba = blur[o + 3];
                canvas[o + 3] = a;
                if (a <= 0.5f / 255f || ba <= 0.5f / 255f) { canvas[o] = p[o]; canvas[o + 1] = p[o + 1]; canvas[o + 2] = p[o + 2]; continue; }
                float dr = p[o] / a - blur[o] / ba, dg = p[o + 1] / a - blur[o + 1] / ba, db = p[o + 2] / a - blur[o + 2] / ba;
                float lt = Luma(p[o] / a, p[o + 1] / a, p[o + 2] / a), dl = Luma(dr, dg, db);
                float gain = dl < 0f ? 1.5f + 10f * kd : 1f + 8f * kl;
                float dim = 1f - kd * 1.8f * (1f - lt) * (1f - lt), lift = kl * lt * lt;
                float cr = (p[o] / a + dr * gain) * dim, cg = (p[o + 1] / a + dg * gain) * dim, cb = (p[o + 2] / a + db * gain) * dim;
                cr += (1f - cr) * lift; cg += (1f - cg) * lift; cb += (1f - cb) * lift;
                canvas[o] = Mathf.Clamp01(cr) * a; canvas[o + 1] = Mathf.Clamp01(cg) * a; canvas[o + 2] = Mathf.Clamp01(cb) * a;
            }
            var under = (float[])canvas.Clone();
            PaintStrokes(canvas, w, h, length, 1f, 0.8f, 0.2f, seed, (float cx, float cy, ref float dx, ref float dy, float[] col) =>
            {
                dx = 0.7071f; dy = -0.7071f;
                MeanAlong(under, w, h, cx, cy, dx, dy, length, col);
                Vary(col, (Thrown((int)(cx * 7f), (int)(cy * 7f), seed * 3 + 11) - 0.5f) * (0.02f + 0.06f * kd));
                return 1f;
            });
            Kept(canvas, px, made);
        }

        /// <summary>Spatter: each point the layer's at a place near it, moved at random as far as the spray radius; the moves
        /// smoothed as much as the smoothness (fine drops at 1, larger blots the more) and scaled back up to their own spread,
        /// so that the radius holds (a point takes the colour of the place it moves to, unless that is clear, and keeps how much
        /// is seen of it); then the drops softened a little the smoother.</summary>
        static void Spatter(Color32[] px, Color32[] made, int w, int h, float radius, float smooth, int seed)
        {
            int n = w * h;
            if (radius < 0.5f) { Array.Copy(px, made, n); return; }
            var f = new float[n * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    f[o] = Thrown(x, y, seed * 13 + 1) * 2f - 1f;
                    f[o + 1] = Thrown(x, y, seed * 13 + 2) * 2f - 1f;
                }
            Gauss(f, w, h, 0.3f + (smooth - 1f) * 0.35f);
            double sum = 0.0;
            for (int o = 0; o < f.Length; o += 4) sum += f[o] * f[o] + f[o + 1] * f[o + 1];
            float k = radius * 0.36f / Math.Max(1e-4f, (float)Math.Sqrt(sum / (2.0 * n)));
            var moved = new Color32[n];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    int sx = Mathf.Clamp((int)Math.Round(x + Mathf.Clamp(f[o] * k, -radius, radius)), 0, w - 1);
                    int sy = Mathf.Clamp((int)Math.Round(y + Mathf.Clamp(f[o + 1] * k, -radius, radius)), 0, h - 1);
                    Color32 own = px[y * w + x], from = px[sy * w + sx];
                    moved[y * w + x] = own.a == 0 || from.a == 0 ? own : new Color32(from.r, from.g, from.b, own.a);
                }
            float soften = (smooth - 1f) * 0.08f;
            if (soften < 0.05f) { Array.Copy(moved, made, n); return; }
            float[] q = Premultiplied(moved);
            Gauss(q, w, h, soften);
            Kept(q, px, made);
        }

        /// <summary>Sprayed strokes: the layer painted again in fine strokes of its own colours all one way (up to the right,
        /// across, down to the right or down), as long as the stroke length, each nearly the colour at its middle and a shade
        /// of its own; then spattered over, in fine drops, six tenths as far as the spray radius.</summary>
        static void SprayedStrokes(Color32[] px, Color32[] made, int w, int h, float length, float radius, int direction, int seed)
        {
            float[] p = Premultiplied(px);
            var canvas = (float[])p.Clone();
            var stroked = new Color32[px.Length];
            if (length < 1f) Array.Copy(px, stroked, px.Length);
            else
            {
                float sdx = direction == 1 ? 1f : direction == 3 ? 0f : 0.7071f;
                float sdy = direction == 0 ? -0.7071f : direction == 2 ? 0.7071f : direction == 3 ? 1f : 0f;
                PaintStrokes(canvas, w, h, length, 1f, 2.5f, 0.2f, seed + 17, (float cx, float cy, ref float dx, ref float dy, float[] col) =>
                {
                    dx = sdx; dy = sdy;
                    MeanAlong(p, w, h, cx, cy, dx, dy, length / 6f, col);
                    Vary(col, (Thrown((int)(cx * 7f), (int)(cy * 7f), seed * 3 + 13) - 0.5f) * 0.35f);
                    return 1f;
                });
                Kept(canvas, px, stroked);
            }
            Spatter(stroked, made, w, h, radius * 0.6f, 1f, seed);
        }

        /// <summary>Sumi-e: as if painted with a wet brush full of black ink on rice paper: the layer softened a little, then
        /// soft strokes up to the right over it (a few degrees either way, about as long as the stroke width and half as wide)
        /// laying ink as dark as the darkest along each wherever that is darker than the rest of it, the more and the blacker
        /// the more the stroke pressure; then its contrast raised as set, for rich blacks.</summary>
        static void SumiE(Color32[] px, Color32[] made, int w, int h, float width, float pressure, float contrast, int seed)
        {
            float[] p = Premultiplied(px);
            var soft = (float[])p.Clone();
            Gauss(soft, w, h, 0.3f + width * 0.04f);
            var canvas = (float[])soft.Clone();
            float press = Mathf.Clamp01(pressure / 15f), len = width * 1.2f;
            var dk = new float[4];
            PaintStrokes(canvas, w, h, len, width * 0.45f, 1.2f, 0.8f, seed, (float cx, float cy, ref float dx, ref float dy, float[] col) =>
            {
                double turn = (-45.0 + (Thrown((int)(cx * 7f), (int)(cy * 7f), seed * 3 + 17) - 0.5) * 20.0) * Math.PI / 180.0;
                dx = (float)Math.Cos(turn); dy = (float)Math.Sin(turn);
                MeanAlong(soft, w, h, cx, cy, dx, dy, len, col, dk);
                float ca = Math.Max(1e-4f, col[3]), da = Math.Max(1e-4f, dk[3]);
                float lm = (0.2126f * col[0] + 0.7152f * col[1] + 0.0722f * col[2]) / ca, ld = (0.2126f * dk[0] + 0.7152f * dk[1] + 0.0722f * dk[2]) / da;
                float ink = 0.95f - 0.35f * press;
                for (int c = 0; c < 3; c++) col[c] = dk[c] * ink;
                col[3] = dk[3];
                return Mathf.Clamp01((lm - ld) * (3f + 12f * press)) * 0.7f;
            });
            Gauss(canvas, w, h, 0.4f);
            float gain = 1f + Mathf.Clamp(contrast, 0f, 40f) * 0.3f / 40f;
            for (int o = 0; o < canvas.Length; o += 4)
            {
                float a = canvas[o + 3];
                if (a <= 0.5f / 255f) continue;
                for (int c = 0; c < 3; c++) canvas[o + c] = Mathf.Clamp01(0.5f + (canvas[o + c] / a - 0.5f) * gain) * a;
            }
            Kept(canvas, px, made);
        }

        /// <summary>How much a picture's lightness changes about each point (premultiplied, so that a shape's outline on clear
        /// counts too): its slope after a blur as wide as `fine`, then smoothed as wide as `broad`; in lightness a point, in the
        /// first of each four floats.</summary>
        static float[] Detail(float[] p, int w, int h, float fine, float broad)
        {
            int n = w * h;
            var l = new float[n * 4];
            for (int o = 0; o < n * 4; o += 4) l[o] = 0.2126f * p[o] + 0.7152f * p[o + 1] + 0.0722f * p[o + 2];
            Gauss(l, w, h, fine);
            var d = new float[n * 4];
            for (int y = 0; y < h; y++)
            {
                int up = Math.Max(0, y - 1) * w, down = Math.Min(h - 1, y + 1) * w;
                for (int x = 0; x < w; x++)
                {
                    int left = Math.Max(0, x - 1), right = Math.Min(w - 1, x + 1);
                    float gx = (l[(y * w + right) * 4] - l[(y * w + left) * 4]) * 0.5f, gy = (l[(down + x) * 4] - l[(up + x) * 4]) * 0.5f;
                    d[(y * w + x) * 4] = (float)Math.Sqrt(gx * gx + gy * gy);
                }
            }
            Gauss(d, w, h, broad);
            return d;
        }

        /// <summary>The artistic filters' grain over a picture (premultiplied, four floats a point): each point a little lighter
        /// or darker at random, the same in red, green and blue, more for each step of the texture (one to three).</summary>
        static void Textured(float[] p, int w, int h, int texture, int seed)
        {
            float k = 0.025f * texture;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    float a = p[o + 3];
                    if (a <= 0f) continue;
                    float v = (Thrown(x, y, seed * 7 + 113) + Thrown(x, y, seed * 7 + 127) - 1f) * k * a;
                    for (int c = 0; c < 3; c++) p[o + c] = Mathf.Clamp(p[o + c] + v, 0f, a);
                }
        }

        /// <summary>Coloured pencil, as a paint program's: the layer drawn again in pencil on paper of the brush's second colour
        /// (as light as the paper brightness says: at naught black, at 50 the colour itself), in strokes of the layer's own
        /// colours, most of them down to the right and some across them, as wide as the pencil width and grainy as pencil on
        /// paper is; laid thick where the layer has edges and detail, the more the stroke pressure, so that where it is smooth
        /// the paper shows through.</summary>
        static void ColoredPencil(Color32[] px, Color32[] made, int w, int h, float width, float pressure, float bright, int seed)
        {
            int n = w * h;
            float[] p = Premultiplied(px);
            float[] detail = Detail(p, w, h, 0.8f, 1.5f);
            float k = (float)Math.Pow(Mathf.Clamp01(bright / 50f), 0.32);
            Color sheet = Strokes.ink2;
            float pr = sheet.r * k, pg = sheet.g * k, pb = sheet.b * k;
            var canvas = new float[n * 4];
            for (int o = 0; o < n * 4; o += 4)
            {
                float a = p[o + 3];
                canvas[o] = pr * a; canvas[o + 1] = pg * a; canvas[o + 2] = pb * a; canvas[o + 3] = a;
            }
            float gain = pressure / 8f, len = 14f + width * 3.5f, wide = 0.5f + width * 0.3f;
            for (int pass = 0; pass < 2; pass++)
            {
                // (the first pass down to the right, the second, fewer and lighter, up to the right across it; each stroke a
                // little off)
                float sy = pass == 0 ? 0.7071f : -0.7071f, most = pass == 0 ? 1f : 0.6f;
                int ps = seed * 7 + 101 + pass * 13;
                PaintStrokes(canvas, w, h, len, wide, pass == 0 ? 1.8f : 0.35f, 0.35f, ps, (float cx, float cy, ref float dx, ref float dy, float[] col) =>
                {
                    int o = (Mathf.Clamp((int)cy, 0, h - 1) * w + Mathf.Clamp((int)cx, 0, w - 1)) * 4;
                    if (p[o + 3] <= 0.002f) return 0f;
                    float turn = (Thrown((int)cx, (int)cy, ps + 1) - 0.5f) * 0.25f;
                    dx = 0.7071f - sy * turn; dy = sy + 0.7071f * turn;
                    float m = (float)Math.Sqrt(dx * dx + dy * dy);
                    dx /= m; dy /= m;
                    MeanAlong(p, w, h, cx, cy, dx, dy, len * 0.5f, col);
                    // (a pencil's colour purer than the colours it is drawn from)
                    float lc = 0.2126f * col[0] + 0.7152f * col[1] + 0.0722f * col[2];
                    for (int c = 0; c < 3; c++) col[c] = Mathf.Clamp(lc + (col[c] - lc) * 1.35f, 0f, col[3]);
                    return Mathf.Clamp01((detail[o] - 0.004f) * 40f * gain) * most;
                });
            }
            // (the pencil's grain: the paper's tooth takes more of a stroke here and less there)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    float a = canvas[o + 3];
                    if (a <= 0f) continue;
                    float tooth = 0.8f + 0.3f * Thrown(x, y, seed * 7 + 109);
                    canvas[o] = Mathf.Clamp(pr * a + (canvas[o] - pr * a) * tooth, 0f, a);
                    canvas[o + 1] = Mathf.Clamp(pg * a + (canvas[o + 1] - pg * a) * tooth, 0f, a);
                    canvas[o + 2] = Mathf.Clamp(pb * a + (canvas[o + 2] - pb * a) * tooth, 0f, a);
                }
            Kept(canvas, px, made);
        }

        /// <summary>Cutout, as a paint program's: the layer as if made of roughly cut pieces of coloured paper: its lightness in
        /// as many levels as set, evenly from its darkest to its lightest, and each piece (the points of a level that touch)
        /// filled with the mean of its own colours, so that a dark shape on light stands out as a silhouette; the pieces' edges
        /// the simpler the more the edge simplicity (the layer smoothed before, and pieces too small for it taken into one
        /// beside them), and nearer the layer's own the more the edge fidelity.</summary>
        static void Cutout(Color32[] px, Color32[] made, int w, int h, int levels, float simple, int fidelity)
        {
            int n = w * h;
            float[] p = Premultiplied(px);
            var s = (float[])p.Clone();
            Gauss(s, w, h, 0.3f + simple * 0.15f * (4 - fidelity) * 0.5f);
            // each point's level by its lightness (halfway between its most and least of red, green and blue, as a paint
            // program's lightness), the levels even from black to white
            var level = new int[n];
            for (int i = 0, o = 0; i < n; i++, o += 4)
            {
                float a = s[o + 3];
                if (px[i].a == 0 || a <= 0.002f) { level[i] = -1; continue; }
                float lit = Mathf.Clamp01((Math.Max(s[o], Math.Max(s[o + 1], s[o + 2])) + Math.Min(s[o], Math.Min(s[o + 1], s[o + 2]))) * 0.5f / a);
                level[i] = Mathf.Clamp((int)(lit * levels), 0, levels - 1);
            }
            // the pieces: the points of one level that touch, each found by a flood from its first
            var piece = new int[n];
            for (int i = 0; i < n; i++) piece[i] = -1;
            var stack = new int[n];
            var size = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (piece[i] >= 0 || level[i] < 0) continue;
                int id = size.Count, top = 0, got = 0, lv = level[i];
                piece[i] = id;
                stack[top++] = i;
                while (top > 0)
                {
                    int j = stack[--top], x = j % w;
                    got++;
                    if (x > 0 && piece[j - 1] < 0 && level[j - 1] == lv) { piece[j - 1] = id; stack[top++] = j - 1; }
                    if (x < w - 1 && piece[j + 1] < 0 && level[j + 1] == lv) { piece[j + 1] = id; stack[top++] = j + 1; }
                    if (j >= w && piece[j - w] < 0 && level[j - w] == lv) { piece[j - w] = id; stack[top++] = j - w; }
                    if (j + w < n && piece[j + w] < 0 && level[j + w] == lv) { piece[j + w] = id; stack[top++] = j + w; }
                }
                size.Add(got);
            }
            // pieces too small for the simplicity taken, point by point from their edges in, into a big enough one beside them
            int least = 1 + (int)(simple * simple * 0.6f);
            for (int sweep = 0; sweep < 64; sweep++)
            {
                bool moved = false;
                for (int j = 0; j < n; j++)
                {
                    int id = piece[j];
                    if (id < 0 || size[id] >= least) continue;
                    int x = j % w, to = -1;
                    if (x > 0 && piece[j - 1] >= 0 && size[piece[j - 1]] >= least) to = piece[j - 1];
                    else if (x < w - 1 && piece[j + 1] >= 0 && size[piece[j + 1]] >= least) to = piece[j + 1];
                    else if (j >= w && piece[j - w] >= 0 && size[piece[j - w]] >= least) to = piece[j - w];
                    else if (j + w < n && piece[j + w] >= 0 && size[piece[j + w]] >= least) to = piece[j + w];
                    if (to < 0) continue;
                    piece[j] = to;
                    size[id]--;
                    size[to]++;
                    moved = true;
                }
                if (!moved) break;
            }
            // each piece its own colours' mean (as much as each is seen); how much is seen kept
            var sum4 = new double[size.Count * 4];
            for (int j = 0; j < n; j++)
            {
                int id = piece[j];
                if (id < 0) continue;
                for (int c = 0; c < 4; c++) sum4[id * 4 + c] += p[j * 4 + c];
            }
            for (int j = 0; j < n; j++)
            {
                int id = piece[j];
                Color32 c0 = px[j];
                double a = id < 0 ? 0.0 : sum4[id * 4 + 3];
                if (id < 0 || c0.a == 0 || a <= 1e-6) { made[j] = c0; continue; }
                made[j] = new Color32(Byte((float)(sum4[id * 4] / a)), Byte((float)(sum4[id * 4 + 1] / a)), Byte((float)(sum4[id * 4 + 2] / a)), c0.a);
            }
        }

        /// <summary>Dry brush, as a paint program's: painted again as with a dry brush (between oil and watercolour): like colours
        /// gathered into patches of one (each point the mean of the most even of the four squares about it, as large as the
        /// brush size), the lights and darks between them made stronger as the brush detail says, and a grain over it as the
        /// texture.</summary>
        static void DryBrush(Color32[] px, Color32[] made, int w, int h, float size, float detail, int texture, int seed)
        {
            Facet(px, made, w, h, 1 + (int)Math.Round(size));
            float[] p = Premultiplied(made);
            // (the lights and darks between the patches made stronger: each colour away from its blur three points round)
            var blur = (float[])p.Clone();
            Gauss(blur, w, h, 3f);
            float k = detail * 0.4f;
            for (int o = 0; o < p.Length; o += 4)
            {
                float a = p[o + 3];
                for (int c = 0; c < 3; c++) p[o + c] = Mathf.Clamp(p[o + c] + (p[o + c] - blur[o + c]) * k, 0f, a);
            }
            Textured(p, w, h, texture, seed);
            Kept(p, px, made);
        }

        /// <summary>Film grain, as a paint program's: an even grain over the layer as strong as the grain, as film's: each point's
        /// colour made lighter or darker by a share at random, so that its hue is kept and the grain is grey, here and there in
        /// specks a little larger; its tones a little faded as an old film's, the blacks lifted and the whites dimmed, the more
        /// the more grain; in its lighter parts (the more of them the larger the highlight area) a smoother grain, and the
        /// colours made lighter and richer as much as the intensity says.</summary>
        static void FilmGrain(Color32[] px, Color32[] made, int w, int h, float grain, float area, float intensity, int seed)
        {
            int n = w * h;
            var fine = new float[n * 4];
            var specks = new float[n * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    fine[o] = Thrown(x, y, seed * 7 + 131) + Thrown(x, y, seed * 7 + 137) - 1f;
                    specks[o] = Thrown(x, y, seed * 7 + 149) + Thrown(x, y, seed * 7 + 151) - 1f;
                }
            var soft = (float[])fine.Clone();
            Gauss(soft, w, h, 1.2f);
            Gauss(specks, w, h, 0.8f);
            // (the grain a share of each colour: at the grain's start of 4, about a tenth either way at its spread)
            float amp = grain * 0.066f, smooth = grain * 0.012f, reach = area / 20f, lift = intensity / 10f;
            float fade = Math.Min(0.5f, 0.26f * (float)Math.Sqrt(Math.Max(0f, grain) / 4f));
            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                if (c.a == 0) { made[i] = c; continue; }
                float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f, l = Luma(r, g, b);
                // (faded: the lightness drawn toward a little over the middle, each colour scaled with it so that its hue is kept;
                // near black, where there is little colour to scale, the rest of the lift grey)
                float raise = (0.6f - l) * fade, k = 1f + raise / Math.Max(l, 0.1f), grey = l + raise - l * k;
                r = r * k + grey; g = g * k + grey; b = b * k + grey;
                // (how much of a highlight the point is: none when the area is naught, the lightest first as it grows)
                float hi = reach <= 0f ? 0f : Mathf.SmoothStep(0f, 1f, (l - (1f - reach)) / Math.Max(0.05f, reach * 0.5f));
                float v = (fine[i * 4] * 0.7f + specks[i * 4] * 2.2f) * amp * (1f - hi) + soft[i * 4] * 2.6f * smooth * hi;
                r *= 1f + v; g *= 1f + v; b *= 1f + v;
                float l2 = Luma(r, g, b), rich = 1f + hi * lift * 0.4f, up = hi * lift * 0.6f;
                r = l2 + (r - l2) * rich; g = l2 + (g - l2) * rich; b = l2 + (b - l2) * rich;
                r += (1f - r) * up; g += (1f - g) * up; b += (1f - b) * up;
                made[i] = new Color32(Byte(r), Byte(g), Byte(b), c.a);
            }
        }

        /// <summary>Fresco, as a paint program's: painted roughly in short, round, hasty dabs: like colours gathered into small
        /// patches (as dry brush's, as large as the brush size), the colours made much starker about a little over the middle
        /// (each keeping its own colour), so that the lights go lighter and the darks nearly black and only the dabs' tops
        /// catch the light, and what is darker than round it drawn darker still (the more so the more the brush detail); a grain
        /// over it as the texture.</summary>
        static void Fresco(Color32[] px, Color32[] made, int w, int h, float size, float detail, int texture, int seed)
        {
            int n = w * h;
            var gathered = new Color32[n];
            Facet(px, gathered, w, h, 1 + (int)(size * 0.5f + 0.5f));
            float[] p = Premultiplied(gathered);
            var l = new float[n * 4];
            for (int o = 0; o < n * 4; o += 4)
            {
                float a = p[o + 3];
                l[o] = a > 0.002f ? Mathf.Clamp01((0.2126f * p[o] + 0.7152f * p[o + 1] + 0.0722f * p[o + 2]) / a) : 0f;
            }
            var round = (float[])l.Clone();
            Gauss(round, w, h, 1.5f + size * 0.5f);
            float tol = 0.02f + (10f - detail) * 0.005f;
            for (int o = 0; o < n * 4; o += 4)
            {
                float a = p[o + 3];
                if (a <= 0.002f) continue;
                float lit = l[o], dim = 1f - 0.8f * Mathf.Clamp01((round[o] - lit - tol) / 0.05f);
                float t = Mathf.Clamp01((lit - 0.25f) / 0.6f), to = (t * t * (3f - 2f * t) * 0.7f + lit * 0.3f) * dim;
                float f = lit > 1e-4f ? to / lit : 0f;
                for (int c = 0; c < 3; c++) p[o + c] = Mathf.Clamp(p[o + c] * f, 0f, a);
            }
            Textured(p, w, h, texture, seed);
            Kept(p, px, made);
        }

        static readonly Color32[] GlowColours =
        {
            new Color32(90, 110, 255, 255), new Color32(150, 90, 255, 255), new Color32(255, 90, 200, 255), new Color32(255, 60, 50, 255),
            new Color32(255, 150, 40, 255), new Color32(255, 235, 60, 255), new Color32(70, 255, 110, 255), new Color32(60, 225, 255, 255),
            new Color32(255, 255, 255, 255),
        };

        /// <summary>Neon glow, as a paint program's: the layer made over, softened, in the brush's two colours and a glow: its
        /// edges and details drawn from the first colour (its darks) to the second (its lights) about a dark middle, so that
        /// what is plain goes dark; and the glow colour shining out of its shadows, as bright as the glow brightness and spread
        /// as wide as the glow size; the larger the glow size, the further the glow reaches into the middle tones and the
        /// lights (below naught, only the deepest shadows).</summary>
        static void NeonGlow(Color32[] px, Color32[] made, int w, int h, float size, float bright, int colour)
        {
            int n = w * h;
            float[] p = Premultiplied(px);
            var l = new float[n * 4];
            for (int o = 0; o < n * 4; o += 4)
            {
                float a = p[o + 3];
                l[o] = a > 0.002f ? (0.2126f * p[o] + 0.7152f * p[o + 1] + 0.0722f * p[o + 2]) / a : 0f;
            }
            Gauss(l, w, h, 0.8f);
            var broad = (float[])l.Clone();
            Gauss(broad, w, h, 2.5f);
            var glow = new float[n * 4];
            float line = 0.2f + size / 24f * 0.6f;
            for (int o = 0; o < n * 4; o += 4) glow[o] = Mathf.Clamp01((line - broad[o]) / 0.15f + 0.5f);
            Gauss(glow, w, h, 1f + Math.Abs(size) * 0.4f);
            Color lo = Strokes.ink, hi = Strokes.ink2;
            Color32 gc = GlowColours[Mathf.Clamp(colour, 0, GlowColours.Length - 1)];
            float strength = bright / 15f * 0.7f;
            for (int i = 0, o = 0; i < n; i++, o += 4)
            {
                Color32 c = px[i];
                if (c.a == 0) { made[i] = c; continue; }
                // (what stands out lighter than round it rises far, what is darker falls less: neon's light lines)
                float dl = l[o] - broad[o];
                float t = Mathf.Clamp01(0.27f + (dl > 0f ? dl * 4f : dl));
                // (and what is nearly white stays white, as a lit tube's middle)
                t = Math.Max(t, Mathf.SmoothStep(0f, 1f, (l[o] - 0.75f) / 0.22f));
                float k = Mathf.Clamp01(glow[o] * strength);
                float r = lo.r + (hi.r - lo.r) * t, g = lo.g + (hi.g - lo.g) * t, b = lo.b + (hi.b - lo.b) * t;
                r = 1f - (1f - r) * (1f - gc.r / 255f * k);
                g = 1f - (1f - g) * (1f - gc.g / 255f * k);
                b = 1f - (1f - b) * (1f - gc.b / 255f * k);
                made[i] = new Color32(Byte(r), Byte(g), Byte(b), c.a);
            }
        }

        /// <summary>Paint daubs, as a paint program's: the layer as if dabbed with a brush as large as the brush size: each point
        /// one of the lighter colours round it (each of red, green and blue as a round of that size has it, a fifth of the way
        /// down from its lightest), then made as crisp as the sharpness; the brush type: simple, light rough or dark rough
        /// (lighter or darker dabs, rough at random), wide sharp or wide blurry (broader dabs, crisper or softer), or sparkle
        /// (with glints of light).</summary>
        static void PaintDaubs(Color32[] px, Color32[] made, int w, int h, float size, float sharp, int kind, int seed)
        {
            int n = w * h;
            float rank = kind == 1 ? 0.95f : kind == 2 ? 0.3f : kind == 5 ? 0.8f : kind == 0 ? 0.92f : 0.88f;
            int r = Math.Max(1, (int)Math.Round(size * (kind == 3 || kind == 4 ? 0.45f : 0.3f)));
            var daubed = new Color32[n];
            Median(px, daubed, w, h, r, 0, rank);
            float[] p = Premultiplied(daubed);
            if (kind == 4) Gauss(p, w, h, 1f + size * 0.05f);
            Crisp(p, w, h, sharp / 7f * 2.2f * (kind == 3 ? 1.6f : kind == 4 ? 0.5f : 1f));
            if (kind == 1 || kind == 2) Textured(p, w, h, 2, seed);
            if (kind == 5)
            {
                // (glints: a few points lit toward white, each with a little cross of light)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (Thrown(x, y, seed * 7 + 139) < 0.992f) continue;
                        for (int q = -2; q <= 2; q++)
                        {
                            float k = q == 0 ? 0.9f : Math.Abs(q) == 1 ? 0.5f : 0.2f;
                            Glint(p, w, h, x + q, y, k);
                            if (q != 0) Glint(p, w, h, x, y + q, k);
                        }
                    }
            }
            // (wet paint a little lighter than the colours under it, and as rich)
            for (int o = 0; o < p.Length; o += 4)
            {
                float a = p[o + 3];
                if (a <= 0.002f) continue;
                float l = Mathf.Clamp01((0.2126f * p[o] + 0.7152f * p[o + 1] + 0.0722f * p[o + 2]) / a);
                float f = l > 1e-4f ? (float)Math.Pow(l, 0.85) / l : 1f;
                for (int c = 0; c < 3; c++) p[o + c] = Mathf.Clamp(p[o + c] * f, 0f, a);
            }
            Kept(p, px, made);
        }

        /// <summary>A point of a picture (premultiplied, four floats a point) lit toward white by the share k, if it is within
        /// the picture.</summary>
        static void Glint(float[] p, int w, int h, int x, int y, float k)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int o = (y * w + x) * 4;
            float a = p[o + 3];
            for (int c = 0; c < 3; c++) p[o + c] += (a - p[o + c]) * k;
        }

        /// <summary>Palette knife, as a paint program's: the layer as if laid on thinly with a palette knife, in flat dabs with
        /// crisp edges, each one colour (a dab for each seed thrown in each square a fifth of the stroke size across, each
        /// point the colour where its nearest seed is, of the layer smoothed the less the more the stroke detail), so that like
        /// dabs side by side run together; their edges as soft as the softness.</summary>
        static void PaletteKnife(Color32[] px, Color32[] made, int w, int h, float size, int detail, float soft, int seed)
        {
            int n = w * h;
            var mid = new Color32[n];
            if (detail < 3) Median(px, mid, w, h, 3 - detail, 0);
            else Array.Copy(px, mid, n);
            Crystals(mid, made, w, h, Math.Max(2, (int)Math.Round(size * 0.2f)), seed);
            float[] p = Premultiplied(made);
            if (soft > 0f) Gauss(p, w, h, soft * 0.3f);
            Kept(p, px, made);
        }

        static void Pixelate(Color32[] px, Color32[] made, int w, int h, int n)
        {
            for (int y0 = 0; y0 < h; y0 += n)
                for (int x0 = 0; x0 < w; x0 += n)
                {
                    int y1 = Math.Min(h, y0 + n), x1 = Math.Min(w, x0 + n);
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            Color32 c = px[y * w + x];
                            float ca = c.a / 255f;
                            r += c.r * ca; g += c.g * ca; b += c.b * ca; a += ca;
                        }
                    int count = (y1 - y0) * (x1 - x0);
                    Color32 one = a <= 0.0001f ? new Color32(0, 0, 0, 0)
                        : new Color32((byte)Mathf.RoundToInt(r / a), (byte)Mathf.RoundToInt(g / a), (byte)Mathf.RoundToInt(b / a), Byte(a / count));
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++) made[y * w + x] = one;
                }
        }

        /// <summary>Sobel's sums for each of red, green and blue (weighed by how much is seen): the edges dark on white.</summary>
        static void Edges(Color32[] px, Color32[] made, int w, int h)
        {
            float[] p = Premultiplied(px);
            var e = new float[3];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    for (int c = 0; c < 3; c++)
                    {
                        float tl = P(p, w, h, x - 1, y - 1, c), t = P(p, w, h, x, y - 1, c), tr = P(p, w, h, x + 1, y - 1, c);
                        float l = P(p, w, h, x - 1, y, c), r = P(p, w, h, x + 1, y, c);
                        float bl = P(p, w, h, x - 1, y + 1, c), b = P(p, w, h, x, y + 1, c), br = P(p, w, h, x + 1, y + 1, c);
                        float gx = (tr + 2f * r + br) - (tl + 2f * l + bl), gy = (bl + 2f * b + br) - (tl + 2f * t + tr);
                        e[c] = 1f - Mathf.Clamp01((float)Math.Sqrt(gx * gx + gy * gy) * 0.5f);
                    }
                    made[i] = new Color32(Byte(e[0]), Byte(e[1]), Byte(e[2]), px[i].a);
                }
        }

        static float P(float[] p, int w, int h, int x, int y, int c)
        {
            x = x < 0 ? 0 : x >= w ? w - 1 : x;
            y = y < 0 ? 0 : y >= h ? h - 1 : y;
            return p[(y * w + x) * 4 + c];
        }

        /// <summary>Grey, lighter where the colour beyond a point (towards the light) is lighter than that before it.</summary>
        static void Emboss(Color32[] px, Color32[] made, int w, int h, float angle, int height, float amount)
        {
            var l = new float[px.Length];
            for (int i = 0; i < px.Length; i++) l[i] = Luma(px[i]) * px[i].a / 255f;
            float rad = angle * Mathf.Deg2Rad;
            int dx = Mathf.RoundToInt(Mathf.Cos(rad) * height), dy = -Mathf.RoundToInt(Mathf.Sin(rad) * height);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int ax = Mathf.Clamp(x + dx, 0, w - 1), ay = Mathf.Clamp(y + dy, 0, h - 1), bx = Mathf.Clamp(x - dx, 0, w - 1), by = Mathf.Clamp(y - dy, 0, h - 1);
                    byte g = Byte(0.5f + (l[ay * w + ax] - l[by * w + bx]) * amount);
                    made[y * w + x] = new Color32(g, g, g, px[y * w + x].a);
                }
        }
    }
}

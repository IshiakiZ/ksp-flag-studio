# Flag Studio

Flags you can change while the game runs, flags that move, and a flag designer in the game.

For Kerbal Space Program 1.12.x. **Needs [Keystone](https://github.com/IshiakiZ/ksp-keystone)**, a separate download
([on SpaceDock](https://spacedock.info/mod/4665/Keystone)): this mod does not load without it.

![The designer open in the Vehicle Assembly Building: a flag made of a picture from the game's own flags, two stars and words, its layers listed under it, the chosen layer's place, size and colour beside it](src/FlagStudio/img/flag-studio-designer.jpg)

## What it does

* **Change a flag while you play.** Save a picture into a flag folder and in a second or two it is that flag everywhere
  the flag is shown: on the flag pole at the space centre, on your craft, on the flags planted on other worlds and in
  the game's list of flags. A new picture is a new flag in the list. There is no need to quit
  the game. PNG and JPG, in any folder named `Flags`, `FlagsAgency` or `FlagsOrganization` anywhere in `GameData`,
  as the game itself reads them; a flag folder made while the game runs is found within twenty seconds.
* **Flags that move.** A GIF in a flag folder is a flag that moves, wherever the flag is shown. It plays at the speed
  the GIF gives, as a web browser plays it, round and round, and stops while the game is paused. A big GIF is made
  smaller as it is read, and a very long one has frames left out (each shown for longer) to keep within the memory you
  allow it.
* **A flag designer, in the game.** A flag in layers: shapes (a box, an oval, a star, a triangle, a diamond, a ring, a
  cross, a saltire, a crescent, a polygon, a chevron, a heart, an arrow and a sun with rays, or any outline at all, its
  points put down and bent with a pen), words in any font on your computer, and pictures from the flag folders. Each
  layer in one colour, fading between two, or in stripes, with an outline if you like, moved by dragging it on the
  flag, sized, turned, slanted and bent into an arc. Start from one of eight starting designs, from an empty field or
  from any flag already in the game. Save, and it is a flag in the list at once; one button more makes it your agency's
  flag or puts it on the craft you are building or flying. Your designs are kept, to be opened and changed again.
* **A paint studio in the designer.** Paint layers, painted on with a brush, an eraser, a line, a fill and a gradient,
  in a colour taken from the flag if you like, mirrored about the flag's middle or turned round it (a star's points, a
  wheel's spokes) if you like, zoomed in to the single point. Layers mixed as a paint program mixes them (multiply,
  screen, overlay and the rest, sixteen ways), clipped to the layer under them, hidden in part by a mask painted in
  black and white, or given a shadow, a glow, an inner shadow, a satin, a colour, a gradient or a pattern laid over
  them or a bevel; adjustment layers, which change the colours of all the layers under them and can be changed again at
  any time; and groups, layers kept together and moved, sized, turned, hidden and seen in part as one. Parts of the flag
  selected with a box, an oval, a lasso or a wand, and painted only there, cut, copied and pasted, or lifted onto a
  layer of their own. Any layer moved (snapping to the flag's middle and sides, the grid and the other layers, as a
  paint program's smart guides do), aligned, and sized and turned by the handles of a box round it, as a paint program's
  free transform. Eighty-five adjustments and filters (brightness and contrast, hue and saturation, levels, curves,
  exposure, shadows and highlights, colour balance, vibrance, a photo filter, a channel mixer, selective colour, a
  gradient map, blur, box blur, surface blur, motion blur, radial blur, an unsharp mask, high pass, median, noise,
  pixelate, crystallize, twirl, wave, pinch, displace, spherize, ripple, ocean ripple, glass, diffuse glow, zigzag,
  shear, wind, diffuse, tiles, trace contour, pointillize, mezzotint, fragment, facet, glowing edges, extrude, oil
  paint, polar coordinates, maximum and minimum, a colour halftone, clouds, difference clouds, fibres, a lens flare,
  lighting effects, accented edges, angled strokes, crosshatch, dark strokes, ink outlines, spatter, sprayed strokes,
  sumi-e, coloured pencil, cutout, dry brush, film grain, fresco, neon glow, paint daubs, palette knife, craquelure,
  grain, mosaic tiles, patchwork, stained glass, a texturizer and more), seen on the flag before they are applied; a
  clone brush, two healing brushes (a mark mended without a seam: from a copy, or from the best match near it), a
  history brush and one that recolours keeping light and dark; a history of every change, to go back to any of them; and
  the keys of a paint program for all of it.

![The paint studio: the Emblem with a sunburst painted behind it (the brush mirrored and turned round the middle), its ring, star and words bevelled and the star and words glowing, the brush's settings beside it](src/FlagStudio/img/flag-studio-paint.jpg)

![Orbit, the moving flag that comes with the mod: a moon going round a world](src/FlagStudio/img/flag-studio-orbit.gif)
![Orbit on a capsule in the Vehicle Assembly Building, moving there as in the list of flags](src/FlagStudio/img/flag-studio-capsule.jpg)

![Words in a font of the computer's own, letters of other languages and all, over a ring and a star](src/FlagStudio/img/flag-studio-words.jpg)

## Install

Copy the `FlagStudio` folder from the download into your KSP's `GameData`, beside `Keystone`. It is on as installed.
It brings one flag of its own to show what a moving flag looks like: **Orbit**, a moon going round a world.

## Using it

* **To change a flag**, save over its picture in its folder with any paint program, or save a new picture into a flag
  folder: your own (`GameData/MyFlags/Flags`, say) or the mod's own `GameData/FlagStudio/Flags`. The game's flags are
  256 by 160 points (1.6 times as wide as high); a picture of another shape is stretched to that.
* **The designer** opens from the Keystone window (under Flag Studio), from a key you choose there, or from the button
  *Design a flag* under the game's own list of flags, at the flag pole or in the buildings where craft are made.
  The flags it makes are saved in `GameData/FlagStudio/Flags`, the designs in `GameData/FlagStudio/PluginData/Designs`.
* **With Livery Studio** (SoySauce's paint program for craft, 1.0.3 or later) installed too, its *Image and stamp* tool
  has a **Flag Studio** button beside *Choose image...*. It opens the designer over Livery Studio's studio, and there
  **Place with Livery Studio** hands the flag over as a picture, to place with a click on the craft: with *Keep
  editable* it stays a picture to move and size, with *Stamp into paint* it is stamped into the paint. No file is
  written and no flag changes. Each mod works without the other.

## The paint studio

The tools are over the flag in the designer.

![A sunburst painted with the brush mirrored and turned round the middle eight times: each stroke drawn sixteen times](src/FlagStudio/img/flag-studio-sunburst.gif)
![Nine looks of one flag: as painted, oil paint, a colour halftone, crystallize, glowing edges, twirl, extrude, pointillize and a lens flare](src/FlagStudio/img/flag-studio-filters.gif)

* **Brush**, **Eraser** and **Line**, each with a size, a hardness and a strength, and the brush and eraser with
  smoothing (the stroke follows the pointer as if pulled on a string, for steadier lines with a mouse). Their **tip**
  can be made an oval at any angle (as a calligraphy pen's flat nib), its dabs spaced apart (a dotted line), and each
  dab put to one side of the stroke or the other, made smaller and turned by chance (a spray, grass, leaves), as a paint
  program's brush settings do; the clone, healing and history brushes take it too. The tip can also be **made from what
  is painted**, as a paint program's brush made from a selection: what is selected of the chosen layer (or all of it),
  by its shape where any of it is clear (a stamp, painted in the colour) or by how dark it is where all of it is solid
  (black paints, white not), the brush as wide as it is; turned, made rounder or narrower, mirrored and scattered as the
  round tip is, and kept while the game runs, *Round again* going back to the round one. A stroke is one step for Undo,
  and is no darker where it crosses itself. Shift-click draws a straight line from where the last stroke ended; with the
  Line, Shift keeps it to every eighth of a turn. Any of the three can be **mirrored** about the flag's middle (left and
  right, top and bottom, or both), for emblems the same on each side, and **turned** round it two to eight times, for a
  star's points or a wheel's spokes (both at once make a kaleidoscope). The brush can also work on what is painted:
  smudge it (as a finger in wet paint), blur or sharpen it, push it along (as clay under a finger: its colours moved,
  not mixed), swell it, draw it in or twirl it where the brush is held (a bloat, a pucker and a twirl, as a paint
  program's liquify), lighten or darken it, give it more colour or less (a sponge, its light and dark kept), copy one
  part of it onto another (the clone brush: Alt-click where to copy from, then paint where it should go), mend a mark
  (the healing brush: a copy from where it was Alt-clicked, which, once the stroke is let go, takes the colour and light
  of where it lands and meets what is round it without a seam; the spot healing brush: paint over a speck, a scratch or
  a stray line, and it is mended from the best match near it, nothing to Alt-click), paint back how it was at a step of
  the history (the history brush: the step chosen by the box at its left in *History*, the oldest kept until one is
  chosen), or give it the colour while keeping its light and dark (to change a painted emblem's colour without painting
  it again).
* **Fill**: the part of one colour that is clicked, or that colour wherever it is, by the colours seen or by the
  layer's own, as near in colour as the tolerance allows, with smooth edges.
* **Gradient**: dragged across the flag, in a gradient of as many colours as you like: the colour to the second, the
  colour to clear, through white, stripes, a spectrum, copper, chrome, gold, a sunset, the sea, or your own (a click on
  its bar puts a stop there, a stop dragged along the bar moves, each stop has its colour and how much of it is seen,
  and two stops at one place make a hard edge); straight along the drag, round, both ways, a diamond, or around where
  it begins.
* **Keep its clear parts clear**, for the brush, the line, the fill and the gradient: only the colour of what is painted
  already changes.
* **Pick**: the colour of the flag where it is clicked (or Alt-click, with any tool that paints).
* **Hand**, and the wheel: the view moved, and zoomed up to sixteen times. The right button moves it, whatever the tool.
  A **grid** over the flag (halves, thirds, quarters or eighths) helps to place things.
* **Select**: a box, an oval, a lasso or the wand (the part of one colour that is clicked, or that colour wherever it
  is), or what a layer covers (a paint layer's paint, or a shape, words or a picture, outline and all; a group's layers
  together), as Ctrl+click on a layer's row in the list selects it; Shift adds to what is selected, Alt takes from it,
  and both keep only where they meet. A point selected in part is put together as a paint program puts it: added, it
  goes as much of the way toward all as the new one is selected; taken away, as much of the way toward nothing; where
  they meet, the one's share of the other (40 % taken from 50 % leaves 30 %; added, 70 %; both, 20 %). *Colour*
  selects across the whole flag as it is seen, as a paint program's Color Range: by the colour clicked, each point as
  much as its colour is near it (wholly that colour, not at all as far off as *Fuzziness* or further); by the reds,
  yellows, greens, cyans, blues or magentas, each point as much as it is that colour, as the selective colour measures
  it (a red wholly, an orange half, a grey not at all); or by the highlights, midtones or shadows, wholly where its
  lightness is within *Lightness from* and *to* (at first the brightest quarter, the middle one or the darkest), the
  less the further beyond, not at all *Fuzziness* beyond. A drag begun within what is selected moves its outline (a
  click within it
  selects nothing), and the arrow keys move it by a point (with Shift, ten); with the Move tool they move the chosen
  layer, what is selected of a paint layer lifted first as a drag within it lifts it. While something is selected,
  every tool paints only there. Its edge can be softened, and it can be grown or shrunk, or outlined in the colour
  (inside it, on it or outside it; everything selected and outlined, a border round the flag). *A border along its edge*
  selects a band as wide as *By* in its place, half inside the old edge and half outside, softened (a paint program's
  Border), and *Smooth it* makes each point as most of those round it are, out to *By* every way: stray points let go,
  holes and notches filled, sharp corners rounded (its Smooth). *Keep what is selected* keeps it with the flag, saved in
  its file (Selection 1, 2..., each can be named and let go): a kept one's name makes it what is selected again, or what
  it does not select (Shift adds it, Alt takes it away, both keep only where they meet), and *Into the chosen one* puts
  what is selected into the one ticked, in its place, added, taken away or met (a paint program's Save Selection and
  Load Selection, its alpha channels). *Size and turn its outline*
  puts the Move tool's handles round what is selected, as a paint program's Transform Selection: dragged, sized, turned,
  slanted or distorted as a layer is, what its outline takes in is selected once it is let go, what is in it left where
  it is; Enter (or *Done*, another tool or layer chosen, or Save) keeps it so, and *Cancel* puts back what was selected.
  The **quick mask** (Q,
  or its switch at the head of the painting tools' settings) makes what is selected a picture over the flag, red where
  it is not selected, painted with any of the tools, a filter or an adjustment, as a paint program's quick mask: black
  takes from what will be selected, white gives back, grey selects in part (the colours black and white meanwhile, and
  as they were after). Q again, and what it has is selected; each is a step for Undo, named in the history. What is
  selected of a paint layer can be **mended** as the healing brushes mend a stroke: *Mend it* fills it from the best
  match near it, made to meet what is round it without a seam (a paint program's content-aware fill), and *Mend it
  from...*, then a click on the flag, from there, what is selected drawn again where it would be copied from as the
  pointer goes (its patch tool). Cut, copy (the chosen layer, or the flag as it is seen) and paste; with the Move
  tool, a drag within what is selected lifts that paint onto a layer of its own and moves it. With *Mend where
  selected paint is lifted from* on, where it was is mended as *Mend it* mends, a soft edge made of the two (a paint
  program's content-aware move). The Move tool's box round the chosen layer (round what is painted, on a paint layer)
  has handles, as a paint program's free transform has: a corner sizes the layer and keeps its shape (with Shift,
  either way alone), a side's middle sizes it one way, Alt sizes it about its middle, a drag just outside a corner
  turns it (with Shift, by 15 degrees), Ctrl on a side's middle slants it, that side sliding along itself (a paint
  program's skew), Ctrl on a corner of a shape, words or a picture distorts it, that corner alone going where it is
  taken (a paint program's distort; with Alt as well, its perspective: the corner at the other end of the side it went
  along goes as far the other way), and the round knob over the box's top bends a shape, words or a picture into an
  arc, as far as a half circle (a paint program's arc warp). Ctrl+T does it to what is selected of a paint layer,
  lifted onto a layer of its own first, and what was selected goes with it. A shape, words or a picture is **warped**
  by the row of styles in its panel, as a paint program's warp: an arch, a bulge, an arc above or below (its one side
  bowed out and spread, as round an arc), a rise, a shell above or below (its one side bowed out and its ends drawn in,
  as a shell's edge), a squeeze, a flag, a wave, a fish (thicker and then pinched, as a fish's body and tail), blown up,
  a fisheye (its middle larger) or a twist (turned round its middle, the more the nearer it is), as far as *How far*
  says either way, and never so far that it folds over itself; or by *Its grid*, sixteen points over its box (its
  corners, two along each side and four within) that the Move tool drags in place of the box's handles, the layer
  drawn smoothly through them (a cubic patch, as a paint program's custom warp; a style it had is made its grid, the
  same warp, to go on from). A layer being moved **snaps**, as a paint program's
  smart guides: its box's sides or middle come to rest on the flag's sides or middle, a line of the grid, or another
  layer's box's sides or middle when within a few points of one, a magenta line showing which; sized by a handle, the
  side it moves snaps so too (a corner keeping the shape, the nearer of its two sides), unless it is turned. With Ctrl
  held, or the switch under the grid off, it goes where it is taken. **Align**, in the layer's panel, puts its box
  against the flag's left side, middle or right side, top, middle or bottom (against what is selected, when something
  is), and *In the middle* puts its box's middle on the flag's. A shape's box, for snapping and aligning, is round what
  it paints, as a paint program aligns a layer by its points: its outline and the line round it, turned and slanted as
  it is (a star by its tips, a turned oval by its curve); for the others, the box the Move tool shows (round a turned
  layer, as turned). Sizing by a handle snaps the side of the box the handles are on.
* **Pen**: a shape of any outline, its points put down one by one, as a paint program's pen draws one. A click puts a
  point down, a corner; a drag pulls its handles out, the outline bending smoothly through it (with Shift, the point
  goes along every eighth of a turn from the last); a click on its first point closes it, and Enter ends it as it is.
  It is filled as it is drawn, in the brush's colour, and its panel gives it an outline, a shadow and the rest, as any
  shape's. *Path*, among the shapes in a shape's panel, makes a box, an oval, a star or any other shape its points, as
  it is drawn. With a path chosen, the pen drags its points and their handles (a smooth point's other handle kept in
  line with it; with Alt, a corner made of it), Alt on a point takes its handles in or pulls them out again, Ctrl on a
  point (or Delete, with it chosen) takes it away, a click on its outline puts a point there, the curve as it was, and
  Shift starts another outline in the same layer: where they overlap, a hole, unless its panel sets them to meet
  another way, as a paint program's path operations: *Combine* adds an outline to those before it, *Subtract* takes
  it away from them, *Intersect* keeps only where it overlaps them, and *Exclude*, as at first, makes a hole where
  they overlap (the buttons set the outline of the point the pen has chosen, as a paint program sets the part of a
  path selected, and the next one begun). *Merge its outlines into what they cover* makes them, for good, the outlines
  of what they cover together as they are set to meet, as a paint program's Merge Shape Components: each curve cut
  where another crosses it, the parts on the edge of what they cover kept as they bent, the rest gone; none of them
  crossing another, each a hole where it overlaps those before it, as at first. A path turned or slanted is edited as
  it is drawn; bent, warped or
  distorted, its points are not shown until that is taken off. Ctrl+Enter, or *Select what
  it takes in* in its panel, selects what it takes in, its holes left out (with Shift, adds it to what is selected;
  with Alt, takes it away from it), as a paint program makes a path a selection. *Stroke it with the brush* paints
  along its outlines with the brush as it paints (its colour, size, hardness, strength and tip) on a new paint layer
  over it, as a paint program strokes a path, and thin at its ends if you like, as if pressed harder in the middle.
  *Words along it* sets words along its first outline, as a paint program sets type on a path: each letter upright on
  it where it comes to, turned as the outline runs there, on its outer side (or on its inner side, reading the other
  way round), their middle at its top or as far round it as you like (or, set to the left or the right, their start or
  their end there). The words keep a copy of the path, whose points the pen moves, puts down and takes away, and whose
  box the Move tool moves, sizes and turns, the letters keeping their size (sized with a group they are in, they
  grow with it); words too long for it go round it no further than where they began. *Words inside it* sets words
  inside its outlines instead, as a paint program sets type in a shape: in lines across its box, each line's words as
  many as fit in the room the path takes in where it lies, to the left, in the middle or to the right of it; words that
  do not fit are left out. *Justified*, each line the path's edge breaks is spread to it, the spaces between its words
  wider; the last line of each paragraph, and a line of one word, are set to the left, in the middle or to the right.
  Words along a path or inside one that do not all fit have a plus in their box's bottom right handle, and their panel
  says how many letters are left out, as a paint program marks type that overflows its box.
* **Type**: a click on the flag sets words there, their first line beginning at it, as a paint program's point type; a
  drag draws a box and sets words inside it, in lines as wide as it is, as its paragraph type (the box is the path they
  are set inside: the Move tool sizes it, the lines set again and the letters keeping their size, and the pen moves its
  corners). Either way they are set to the left, in the brush's colour, and typed in their panel; a click on words
  chooses them. Words not along or inside a path keep the side they are aligned to where it was as they are typed,
  or as their letters are set further apart: aligned to the left, they grow to the right, as a paint program's point
  type does (aligned to the right, to the left; in the middle, either way).
  *In a box, as paragraph type* (in their panel) sets point words inside a box round their lines, where they were; *At
  a point again* sets words inside a path at a point once more, where they were, each line as it was set a line of its
  own, as a paint program converts point type and paragraph type (it leaves out words that did not fit the box; here
  they are kept, in lines below the others).
  *The type mask* (T again, or its switch over the chosen layer's settings) makes the words typed a selection, not
  words on the flag, as a paint program's type mask tool: as they are typed they show clear in a red tint over the
  flag, and once done (*Done: select their letters*, with Shift added to what is selected, Alt taken from it, both
  only where they meet; or another tool or layer chosen, a click on the flag, or the flag saved) their letters are
  selected. While they are typed they are a layer of their own, *Type mask* in the list, painted on the flag nowhere;
  done, it is taken away, and the layer chosen before is chosen again.

Each layer has a **blend**: normal, multiply, screen, overlay, darken, lighten, colour dodge, colour burn, hard light,
soft light, difference, exclusion, hue, saturation, colour or luminosity, worked out as the W3C's standard for them
gives. A layer may be **clipped** to the one under it (seen only where that one is), and may have a **mask**: black
hides it, white shows it, painted with the same tools. Any layer may have a **shadow or glow** under it, in any colour,
moved across and down, soft or hard; spread all the way and not moved, it is an outline, for words, pictures and paint
as for shapes. An **inner shadow or glow** lies over the layer along its edges inside, as if it were cut into the flag
(moved, the light's side shaded; not moved, a glow from all its edges; spread all the way, an outline inside its edge).
A **satin** lies over the layer in its colour where two copies of its shape, moved apart along an angle and softened,
differ (or, turned about, as it begins, where they agree): the soft shading of satin cloth, its angle kept on the flag.
A **colour overlay** lays one colour over the layer's own, as strongly as you like; a **gradient overlay** lays a
gradient over it: gold, silver, bronze, any two colours or the gradient tool's of more (where they are clear, the
layer's own colour shows), straight across at any angle, round from its middle, both
ways from it, a diamond or around it; and a **pattern overlay** lays stripes, checks, dots, a grid, chevrons, waves,
stars or diamonds over it in a colour of their own, as big as you like, one of their marks on the layer's middle. All
three lie over the fill of a shape or words but under its outline, and the gradient's and the pattern's angles are
kept on the flag when the layer is turned, so an emblem stays lit from above. Any layer may be **raised** too, a
bevel: its edges lit on the light's side and shaded on the other, as wide and as strong as you like, the light from
any side. An **adjustment layer** (*+ Adjust*) is brightness and contrast, hue, levels, curves, exposure, colour
balance, vibrance, invert, black and white, posterize, threshold, solarize, a gradient map (in two colours or the
gradient tool's), a photo filter, a channel mixer or
selective colour kept as a layer of its own: it changes the colours of all the layers under it (clipped, of the one under
it alone), has a mask, a blend and how much it is seen as any layer has, and its settings can be changed again at any
time. Shapes, words and pictures can be **bent** into an arc, up or down in the middle (words round a mission patch, a
ribbon under an emblem). **Words** can have their letters set further apart or closer, and more lines than one (Enter
begins another), the lines as far apart as you like and each to the left, in the middle or to the right, and can be
set along a path (see the pen). *Merge down* paints a layer into the one under it, and any layer can be made a paint
layer, seen as it was: its styles are painted into it, and its mask kept (or, where it has a style, painted in with
them). A paint layer can be turned over, across or down (only what is selected, if something is).

**Groups** keep layers together, as a paint program's layer groups: *+ Group* (or Ctrl+G) puts the chosen layer in a
group of its own, a layer added while a group is chosen goes in at its top, and a layer's Up and Down take it into an
open group or out of one at its edge (past a folded one). A group can be named, hidden, seen in part and folded, its
layers' rows not shown in the list (the - by its name; + shows them again). Its layers are painted as they would be
without it, then as much of them seen as it is, so a group half seen is seen as one, not each of its layers through the
others. Chosen, it has the Move tool's box round its layers: moved, sized (keeping its shape) or turned by its handles,
nudged, aligned or put in the middle, they all go with it, and copied or taken away, they go too. A layer in a group is
clipped only to one in the same group, and merged down only into one. Ctrl+Shift+G lets go of the chosen group, its
layers left where they are. Flag Studio 0.1.0 opens a design with groups with its layers as they lie, the groups gone.

![The adjustments and filters in menus as a paint program's, oil paint seen on the flag before it is applied](src/FlagStudio/img/flag-studio-oil.jpg)

**Adjustments and filters**, of a paint layer or of its mask, and only within what is selected when something is:
brightness and contrast; hue, saturation and lightness (or all of it one hue); levels; curves (what black, a quarter,
the middle, three quarters and white become, smooth between them: an S for more contrast; on the lightness alone if
you like, the colours kept); colour balance; vibrance (the dull colours made richer, the vivid ones hardly, and
saturation); a photo filter (a glass of the brush's colour, or a warm or a cool one, the lightness kept or darker as a
real glass); a channel mixer (each of red, green and blue made of all three, or black and white made of them as you
choose); selective colour (the reds, yellows, greens, cyans, blues, magentas, whites, neutrals or blacks alone given
more or less cyan, magenta, yellow or black, as a printer's inks: by a share of the ink there, or by as much as the
amount); exposure (in stops, as a camera's, with an offset and a gamma); shadows and highlights (the darks lightened
where what is about them is dark, the lights darkened where it is light); invert; black and white; posterize;
threshold; solarize; equalize (the tones spread evenly from black to white); blur; motion blur; unsharp mask; median
(specks and scratches taken out, edges kept; with a threshold, dust and scratches); noise; pixelate; find edges;
emboss; a gradient map (each colour by how light it is, along the gradient tool's colours from their start for the
darkest to their end for the lightest); twirl; wave (as a flag
in the wind, its crests lighter and its troughs darker); pinch or bulge; polar coordinates (wrapped round the middle,
so that stripes across become rings and stripes down rays, or the other way round); radial blur (a spin round the
middle, or a zoom toward it); crystallize (cells of one colour each); offset (moved across and down, what goes off one
side clear or wrapped round onto the other, for a pattern that repeats); maximum and minimum (the light, or the dark,
spread by a radius, round or square: on a clear layer what is painted grows, or shrinks in from its edges, as a mask's
white is spread or choked); a colour halftone (printed in dots of cyan, magenta, yellow and black, each in rows at its
own angle as a printer's screens lie, or black dots alone); clouds in the two colours; difference clouds (the clouds
taken from the layer's colours as a difference: with black and white, the layer turned to its opposite where they are
white; again and again, veins as of marble); fibres (streaks down the layer in the two colours, as a woven cloth's or
a grain, as long and as stringy as set); a lens flare (a bright light where you click, as a camera's lens sees it: a
white core in a warm glow, rays, a faint ring, and the lens's own reflections along the line through the middle);
lighting effects (lit by a spot, a bulb or a light from far away, put where you click, as bright and as glossy as set,
as plastic or as metal, with a room's light about it, the layer raised by a texture of its own lightness or colours);
box blur (each point the average of a square round it, as wide as the radius, each counted alike); surface blur (soft
where the colours are near alike, as far as the radius, the edges between them kept, as the threshold sets); the
unsharp mask's threshold (what differs from about it by less, left as it was, so a faint grain is not sharpened); high
pass (the edges alone about a middle grey: on a copy set to overlay over what it was, it sharpens it);
displace (each point moved by a map, across by its red and down by its green or both ways by its lightness: two
clouds, the layer's own colours or the nearest paint layer under it, stretched or tiled; what comes from past the
edges wrapped round or the edge's own);
ocean ripple (as if under water: small waves at random bending the layer, as large and as strong as set); glass (as
if seen through glass of blocks, a canvas's weave, frost or tiny lenses, as large, as smooth and as strong as set,
or the other way); diffuse glow (as if through a soft diffusing glass: a glow of the brush's second colour over the
lightest parts, as strong, as grainy and as far down toward the darker parts as set);
spherize (wrapped round a ball, its middle swelled toward you, or
pressed into a bowl; across only or down only, round a drum); ripple (small waves both ways, as water's face); zigzag
(rings from the middle as a stone thrown into a pond makes: out and in, round and back, or both); shear (each row moved
across along a curve through the top's, the middle's and the foot's amounts, what comes in at a side the edge again or
wrapped round from the other); wind (light blown across in thin streaks; blast longer, stagger begun apart; from the
left or the right); diffuse (each point from one near it at random: any, only darker, only lighter, or the most like
it, along the edges); tiles (square tiles moved at random up to the offset, clear, a colour, the layer turned about
or as it was between them); trace contour (thin lines where red, green or blue crosses a level, on white, as a
contour map's); pointillize (dots of the layer's own colours at random, a little changed as a painter's dabs are, on
the second colour as a canvas or on nothing); mezzotint (black and white alone, or the strongest colours, each point on
at random as often as it is light, in dots, lines or strokes); fragment (copies moved apart round a circle and
averaged, as a picture shaken); facet (like colours clumped into flat blocks, the edges kept sharp); glowing edges
(the edges between colours made to glow on black, as neon, as wide, bright and smooth as set); extrude (squares raised
toward you as blocks or pyramids, at random or as they are light, seen from above the middle so that those further out
show their sides, lit from the top left; the blocks' fronts the picture or one colour); oil paint (the colours drawn
along brush strokes that follow the edges between colours, as long and as blended as set, the paint as thick and as
grooved by the bristles as set and lit from an angle); craquelure (as if painted on a plaster raised in relief, cracked
in a fine net that follows the layer's shapes, as far apart, as deep and as bright as set); grain (regular, soft,
sprinkles, clumped, contrasty, enlarged, stippled, horizontal, vertical or speckle, as strong and as stark as set);
mosaic tiles (small tiles, a little uneven, with grout between them, as large, as wide and as light as set); patchwork
(squares each of the colour most of it has, raised or sunk at random as much as set); stained glass (cells of one colour
each outlined in lead of the brush's colour, lit from behind in the middle); texturizer (as if painted on canvas, brick,
burlap or sandstone, as large and as raised as set, lit from the side chosen); accented edges (smoothed, its edges drawn
over in chalk or in ink as the edge brightness says); angled strokes (painted again in diagonal strokes, the light
parts' one way and the dark parts' the other); crosshatch (hatched both ways on the diagonals as if in pencil, its
details kept and its edges roughened); dark strokes (the darks nearer black in short, tight strokes, the lights nearer
white in long ones); ink outlines (drawn again as with a pen, its edges outlined in ink); spatter (as if sprayed with a
spatter airbrush, in drops or blots); sprayed strokes (painted again in sprayed strokes all one way); sumi-e (as with a
wet brush of black ink on rice paper, soft and dark); coloured pencil (drawn again in pencil strokes of its own colours
on paper of the brush's second colour, the paper showing where it is smooth); cutout (as if made of roughly cut pieces
of coloured paper, as many levels as set, each piece one colour); dry brush (like colours gathered into patches, as with
a dry brush between oil and watercolour); film grain (an even grain as film's, its tones a little faded, the lighter
parts smoother, lighter and richer as set); fresco (painted roughly in short, round dabs, starker, with dark edges round
its details); neon glow (made over in the brush's two colours, softened, a glow of the colour chosen shining out of its
shadows); paint daubs (as if dabbed with a brush: simple, rough, wide or sparkling, as crisp as set); palette knife
(laid on thinly in flat patches with crisp edges, as with a palette knife). The flag shows each as it would be, worked
out beside the game, which does not wait for it, and nothing is changed until *Apply*. They are in groups, as a paint
program's menus (adjustments, artistic, blur, brush strokes, distort, noise, pixelate, render, sharpen, stylize, texture
and other), a tab for each.

**Keys**, while the pointer is over the designer: V move, B brush (Shift+B: the brush that recolours), R smudge (again:
blur, then sharpen), P push (again: bloat, pucker, then twirl; Shift+P the pen: Enter ends a path as it is, and
Ctrl+Enter selects what it takes in), O lighten (again: darken, then the sponge's more colour and less), S clone, J
the spot healing brush (again: the healing brush), Y the history brush, E eraser, U line, G fill (again: the
gradient), T type, I pick, H hand, M select (again: the oval), L lasso, W wand, Q the quick mask (again: what it has,
selected). `[` and `]` change the brush's size (with Shift, its hardness), and 1 to 0 its strength. X swaps the two
colours, and D makes them black and white. Hold the space bar for the hand. Ctrl+Z undoes and Ctrl+Y redoes. Ctrl+A
selects everything, Ctrl+D nothing, and Ctrl+Shift+I the rest. Ctrl+C copies (with Shift, as the flag is seen), Ctrl+X
cuts, Ctrl+V pastes, and Ctrl+J copies to a layer of its own (with Shift, cuts). Ctrl+T sizes, turns and slants the
chosen layer by the Move tool's handles (what is selected of a paint layer lifted first), and Ctrl held while moving or
sizing it stops it snapping (on a side's middle, it slants it). Delete clears what is selected (with the pen, it takes
its chosen point away), Alt+Delete fills it with the colour, and Ctrl+Delete with the second. Ctrl+E merges down, and
Ctrl+G puts the chosen layer in a group (with Shift, lets go of the chosen group). Ctrl+I inverts, Ctrl+Shift+U makes
it black and white, Ctrl+U opens hue and Ctrl+L levels. Ctrl with + or - zooms, and Ctrl+0 shows all of the flag. The
arrow keys move what is selected by a point (with Shift, ten) with the Select tool, and the chosen layer with the Move
tool.

## Settings

In the Keystone window (the keystone button on the game's toolbar, or Alt-K), under **Flag Studio**: whether flags
change as you save them, whether GIF flags move, how fast they play, and a key for the designer. Its page also has a
button to read every flag folder again. With Keystone 0.11.0, two finer details in its Advanced view: the largest side
a moving flag is made (512 points as installed) and the most memory one moving flag may take (96 MB as installed).

## Good to know

* A picture taken away from a flag folder stays in the list until the game is started again: the game keeps what it
  has loaded. A picture put back, or saved over, is read again.
* A GIF and a picture with the same name in the same folder: the GIF is the flag. Take the GIF away and the picture
  is the flag again.
* DDS, TGA and MBM pictures are read only when the game starts, as before; it is PNG, JPG and GIF that it reads again.
* A GIF always plays round and round: how many times its maker asked for is not used.
* Every frame of a moving flag is kept on the graphics card while the game runs, whether the flag is shown or not, so
  that it costs next to nothing to play: the mod's page in the Keystone window says how much they take (Orbit, 40 frames,
  33 MB). A long or large GIF is made smaller to keep within the most it may take, 96 MB as installed.
* The flags and designs you make are inside the `FlagStudio` folder: keep a copy of them before you delete it. A craft
  or a save whose flag has gone shows the game's own flag in its place.
* The designer makes its own Arial as it first opens in a game, which holds the game up for a moment (a tenth of a
  second to a few seconds: it reads the computer's fonts); the first words in each other font take about a hundredth of
  a second, and words typed after that cost nothing.
* A paint layer is 512 by 320 points, twice the game's flag each way. Its points are kept beside the design, as PNG.
* Undo goes back 80 steps, but keeps no more than 40 paint layers' worth of points (about 26 MB): with much painting,
  the oldest steps go first. *History* lists the steps kept, each named by what was done (moved, painted, a layer
  added...), and a click on one goes back to it, or on again to one gone back from; the box at a step's left is the step
  the history brush paints back. Going back or on to a step chooses the layer that was chosen there, as a paint
  program's history does (Undo after a layer was added chooses the one chosen before it).
* While the pointer is over the designer, the keys are its own: the game's (staging, the editor's undo and the rest)
  wait until the pointer leaves it.

## Works on

Windows 11 (Direct3D 11): made there and tried in the game. A picture saved over a flag showed in 0.5 to 1.6 seconds, on
the flag pole, a craft and the game's list of flags; a GIF played on the flag pole at the space centre, on a capsule, on
a flag planted on the launch pad and in the list of flags, filmed with no flicker; the designer painted words in Arial,
Georgia and Segoe UI, saved flags, and put them on the agency, on a craft in the building and on a craft in flight. The
designer was worked by hand too, with the mouse and keys: a layer dragged, words typed, a font and a picture chosen, the
flag saved and put on a craft. With the designer shut the mod takes about 0.003 ms of a frame; open, about half a
millisecond. Run on Keystone 0.11.1 and 0.12.0. The paint studio was tried in the game through the mod's test call:
every tool, blend, mask, shadow, bevel, selection, adjustment, filter, group and key, filmed with no flicker. The flag
is painted again on a thread of its own (the whole of it, five layers, in 60 to 190 ms; while a stroke is drawn, only
the part it changes), so the game does not wait for it.

With Livery Studio 1.0.4 beside it (2026-12-14 and 15), the designer was opened from Livery Studio's button in the VAB
and the SPH, over its studio, and worked by hand there: strokes, words typed, the wheel and keys stayed in the designer
and painted nothing on the craft, and a click beside it reached the studio. Its flag was placed on a rocket, kept
editable and stamped into the paint, and on a plane, with Livery Studio's mirrored copy; the designer over the studio
and a hand-over were filmed with no flicker. Each mod was run without the other.

With ZTheme 1.2.2 (a dark theme for the game's windows, on HUDReplacer 1.4.2) on 2026-12-18, the designer took its dark
look, as the game's own windows do, and stayed easy to read; the flag, its layers and its words drawn as without it.

## Licence

[CC BY 4.0](LICENSE): use it, change it and pass it on as you like, as long as you credit Ishiaki and link back here.

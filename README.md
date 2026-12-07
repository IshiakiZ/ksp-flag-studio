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
  cross, a saltire, a crescent, a polygon and a chevron), words in any font on your computer, and pictures from the
  flag folders. Each layer in one colour, fading between two, or in stripes, with an outline if you like, moved by
  dragging it on the flag, sized and turned. Start from one of eight starting designs, from an empty field or from any
  flag already in the game. Save, and it is a flag in the list at once; one button more makes it your agency's flag or
  puts it on the craft you are building or flying. Your designs are kept, to be opened and changed again.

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
* The first words the designer draws in a game hold the game up for about a tenth of a second, and the first in each
  other font for about a hundredth; words typed after that cost nothing.

## Works on

Windows 11 (Direct3D 11): made there and tried in the game. A picture saved over a flag showed in 0.5 to 1.6 seconds,
on the flag pole, a craft and the game's list of flags; a GIF played on the flag pole at the space centre, on a capsule,
on a flag planted on the launch pad and in the list of flags, filmed with no flicker; the designer painted words in
Arial, Georgia and Segoe UI, saved flags, and put them on the agency, on a craft in the building and on
a craft in flight. The designer was worked by hand too, with the mouse and keys: a layer dragged, words typed, a font
and a picture chosen, the flag saved and put on a craft. With the designer shut the mod takes about 0.003 ms of a
frame; open, about half a millisecond. Run on Keystone 0.11.1 and 0.12.0.

## Licence

[CC BY 4.0](LICENSE): use it, change it and pass it on as you like, as long as you credit Ishiaki and link back here.

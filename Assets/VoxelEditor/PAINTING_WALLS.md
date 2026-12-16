# Painting walls

Put windows, gates, drains, holes and pillars on the walls of a voxel level by hand, or erase the ones the
level generator placed.

## Start

1. Open a scene with a voxel level, such as `Assets/Scenes/Generated.unity`. Don't press Play.
2. Choose **Tools > Paint Walls**. A panel of pictures appears in the top left of the Scene view.
3. Fly inside a room: hold the right mouse button and use WASD. From outside the level you would be painting
   its outer walls.
4. Pick a picture, then click a wall. Green shows what the piece will cover. Red shows what will be erased.
5. Save the scene.

To stop painting, pick another tool, such as Move (W).

## Controls

| To do this | Do this |
|---|---|
| Place the chosen piece | Click a wall |
| Place it several times in a row | Click and drag along the wall |
| Erase to plain brick | Shift+click, or pick **Plain brick** |
| Switch erasing on or off | X |
| Give a wall back to the generator's rules | Pick **Auto**, then click the wall |
| Previous or next piece | `,` or `.` |
| Switch between Block, Face, Ramp and Wall modes | F |
| Undo | Ctrl+Z |

Hover over a picture to see its name.

## The pieces

- **Large windows** (barred, arched, arrow slit, grate, vent, chapel, round) are two blocks high. The block you
  click is the bottom half, unless it's the top of the wall, in which case the window moves down to fit.
  They don't fit on walls one block high.
- **Small windows and the hole** are one block high and snap to the nearest of two positions: the middle of a
  block, or centred on the line between two blocks. For mid-height on a wall two blocks high, click near the
  line halfway up. The green outline shows where it will go. Dragging keeps the whole row at the height you
  started at.
- **Gate and drain** are one block high and are drawn to stand on the floor, so click the bottom block.
- **Pillar** fills the full height of the wall.

A new piece replaces whatever it touches. Erasing any part of a window or pillar removes all of it.

## Good to know

- **Generate, Previous Seed and Next Seed remove everything you painted.** They ask first, and Ctrl+Z brings it
  back. To keep a painted level for good, save the scene under another name and remove its `LevelGenerator`
  component.
- **In Play mode, the exit builds a new level without your painting.** The painted level comes back when you
  stop playing.
- **Torches don't move out of the way.** If one is in front of a window, drag it or delete it. They're under
  `[Contents]` in the level object.
- **Painting only changes how walls look.** Collision stays the same, and gates and holes don't open.

## If it doesn't work

- **No panel:** select the level object in the Hierarchy and choose **Tools > Paint Walls** again.
- **No highlight on a wall:** the camera may be inside a block. Move it into the room.
- **A wall can't be painted:** only walls whose block type has a Tile Theme with a wall sheet can be.

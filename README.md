<<<<<<< HEAD
# WFC-Procedural-Generation

# Milestone 1
How the WFC generator works

The basic idea is pretty simple. You give it a small example picture, it chops that picture into tiny squares, learns which squares are allowed to sit next to each other, and then builds a new, bigger picture piece by piece while following those rules. The result looks like the original up close but is never an exact copy.

## WFC Pipeline

First, it reads the image. Unity hands over the PNG’s pixels and every distinct colour gets a number, so from then on the picture is just a grid of numbers.

Next, it cuts the image into patterns. A small N×N window (the “kernel”, for example 3×3) slides over every spot in the image, and each square it sees becomes a pattern. Duplicates are merged into one, and it remembers how often each one showed up. If you want, it can also add rotated and mirrored copies of every pattern.

Then it works out the neighbour rules. For every pair of patterns it checks whether pattern B can sit to the right of pattern A, above it, and so on. They’re allowed to be neighbours if their overlapping edge matches exactly, and how wide that edge is comes from the overlap setting.

After that it sets up the output grid. The output is split into cells, and each cell will eventually hold one pattern. At the start, every cell could still be anything.

Then it plants a seed: a random cell gets a random piece of the input image to start from.

Now the main loop begins. It picks the next cell (which one depends on the heuristic you chose) and randomly chooses one of the patterns still allowed there, with more common patterns being more likely. Then it propagates: the neighbouring cells drop any patterns that no longer fit, which can make their neighbours drop some too, rippling outward across the grid. This repeats until every cell is decided.

If it gets stuck, meaning some cell ends up with no options left (a “contradiction”), it starts over with a new seed derived from the original. It keeps trying up to the max attempts.

Finally, it draws the result. Each cell’s pattern is painted into a texture, which is shown on a sprite in the scene. When animating, cells that aren’t decided yet show a blurry average of what they could still become, and they sharpen as the picture fills in.

## Editor Parameters 
- Kernel Size (2 to 16) is the size of the squares
- Overlap (1 to N−1) is how many columns or rows two neighbours must share.
- Symmetry (1 to 8) adds rotated and mirrored copies
- Periodic Input treats the input as tileable, so patterns can wrap around its edges 
- Duplicates decides how repeated patterns are weighted: WeightByFrequency makes common patterns show up more often, while Uniform makes all patterns equally likely

- Output Width and Output Height set the size of the generated image in pixels
- Periodic Output makes the result tile seamlessly

- Heuristic is the order the picture gets built in
- MinimumEntropy always fills the most constrained cell first
- BreadthFirst grows outward from the start in rings
- DepthFirst snakes away along a path and then fills in the gaps
- Seed controls the randomness, so the same seed gives the same picture every time
- Randomize Seed picks a new seed on each run
- Max Attempts is how many times it may restart before giving up

- Pixels Per Unit controls how big the result appears in the scene
- Show Superposition turns the blurry “still deciding” preview on or off while animating
- Undecided Color is the colour of empty cells when that preview is off
- Generate On Start makes it generate automatically when you press Play
- Animate lets you watch it build step by step, and Steps Per Frame controls how fast that goes

<p>
  <img src="M1_Labyrinth_Example.png" alt="Milestone 1 labyrinth example" width="32%">
  <img src="M1_Rouge_Example.png" alt="Milestone 1 rouge example" width="32%">
  <img src="M1_Skyline_Example.png" alt="Milestone 1 skyline example" width="32%">
</p>

# Milestone 2

Milestone 1 could make new pictures, but you had little say in what came out. Milestone 2 adds ways to steer the result: you can make some colours more common, force things into certain places, rebuild just one part of the map, and make sure the whole map is actually walkable.

## Examples

### Rouge dungeon: Connectivity Mode

These dungeons show what the Connectivity Mode parameter does, with floor and doors marked as walkable.

| None | RemoveIslands | BridgeIslands |
|:---:|:---:|:---:|
| <img src="M2_Rouge_Without_Conectivity.png" alt="Dungeon without connectivity" width="280"> | <img src="M2_Rouge_Remove_Islands.png" alt="Dungeon with RemoveIslands" width="280"> | <img src="M2_Rouge_Bridge_Islands.png" alt="Dungeon with BridgeIslands" width="280"> |

- **None** leaves the map exactly as WFC made it. Every room looks fine on its own, but some rooms and whole groups of rooms can't be reached from the rest.
- **RemoveIslands** keeps only the biggest connected area and fills everything else with wall. This is the same map as the first one: everything left can be reached, but a large part of the dungeon is now empty.
- **BridgeIslands** connects the separate areas with new corridors instead of deleting them. The dungeon stays full of rooms and the player can walk through all of it, but it takes longer to generate.

### Skyline: Match Input Edges

With Match Input Edges set to Bottom, the bottom of the output has to look like the bottom of the input, so the ground always ends up under the buildings.

<img src="M2_Skyline_Constrain_Bottom.png" alt="Skyline with the bottom edge constrained" width="400">

## What changed in the pipeline

The basic pipeline is the same as before, with a few extra steps along the way.

After the image is cut into patterns, their weights can be adjusted. Every colour has its own multiplier, so you can ask for more floor or fewer windows. There is also a directional bias, which favours patterns that stretch horizontally or vertically.

Before the random starting piece is placed, the constraints are applied. Each constraint removes the patterns that would break its rule, and that propagates to the neighbours like any other choice. An output edge can be told to look like the same edge of the input, for example so a skyline always has ground at the bottom. You can also paint rectangles that must be a certain colour.

During the main loop, the temperature decides how adventurous the choices are. Low values stick to the most common patterns, while high values use the rare ones more often. There are also two new orders for filling in the cells.

Once a map is finished, you can regenerate just one part of it. Everything outside the selected area is locked in place, and WFC fills the gap again so that it still fits its surroundings.

## Connecting the map

WFC only checks that neighbouring pieces fit together, so it has no idea whether the whole map makes sense. In the dungeon example this left rooms floating around with no way to reach them.

To fix this, you mark which colours are walkable. When the map is done, the generator finds all the separate walkable areas and treats the biggest one as the main area. It then looks for the shortest path to the nearest island, frees the cells around that path, and lets WFC rebuild them with the rule that the path must be walkable. Because WFC builds the corridor itself, it matches the style of the rest of the map. This repeats for the other islands, and any that are too small or can't be connected are filled in with wall.

## Editor Parameters

- Temperature controls the variety: 1 keeps the input's proportions, lower is more uniform, higher is more varied
- Directional Bias favours horizontal or vertical structures, and Bias Strength sets how strongly
- Heuristic has two new options: Scanline goes row by row from the bottom, and Random picks cells in random order

- Palette lists every colour of the input image
- Weight makes a colour more or less common
- Walkable marks the colours the player can stand on

- Match Input Edges makes the chosen output edges look like the same edges of the input
- Painted Regions forces rectangles of the output to a chosen colour

- Connectivity Mode decides what happens to areas that can't be reached
- None leaves the map as it is
- RetryUntilConnected generates again with new seeds
- RemoveIslands keeps the biggest area and fills in the rest
- BridgeIslands builds corridors to the islands and fills in what it can't connect
- Custom Fill Colour and Fill Colour choose what removed islands are filled with
- Max Retries is how many extra maps RetryUntilConnected may try
- Max Bridges is the most corridors BridgeIslands may build
- Repair Radius is how many cells around a corridor get rebuilt
- Min Bridge Size is the smallest island worth connecting

- Regenerate Area is the part of the map that gets rebuilt when you press Regenerate Region
=======
# WFC-Procedural-Generation

# Milestone 1
How the WFC generator works

The basic idea is pretty simple. You give it a small example picture, it chops that picture into tiny squares, learns which squares are allowed to sit next to each other, and then builds a new, bigger picture piece by piece while following those rules. The result looks like the original up close but is never an exact copy.

## WFC Pipeline

First, it reads the image. Unity hands over the PNG’s pixels and every distinct colour gets a number, so from then on the picture is just a grid of numbers.

Next, it cuts the image into patterns. A small N×N window (the “kernel”, for example 3×3) slides over every spot in the image, and each square it sees becomes a pattern. Duplicates are merged into one, and it remembers how often each one showed up. If you want, it can also add rotated and mirrored copies of every pattern.

Then it works out the neighbour rules. For every pair of patterns it checks whether pattern B can sit to the right of pattern A, above it, and so on. They’re allowed to be neighbours if their overlapping edge matches exactly, and how wide that edge is comes from the overlap setting.

After that it sets up the output grid. The output is split into cells, and each cell will eventually hold one pattern. At the start, every cell could still be anything.

Then it plants a seed: a random cell gets a random piece of the input image to start from.

Now the main loop begins. It picks the next cell (which one depends on the heuristic you chose) and randomly chooses one of the patterns still allowed there, with more common patterns being more likely. Then it propagates: the neighbouring cells drop any patterns that no longer fit, which can make their neighbours drop some too, rippling outward across the grid. This repeats until every cell is decided.

If it gets stuck, meaning some cell ends up with no options left (a “contradiction”), it starts over with a new seed derived from the original. It keeps trying up to the max attempts.

Finally, it draws the result. Each cell’s pattern is painted into a texture, which is shown on a sprite in the scene. When animating, cells that aren’t decided yet show a blurry average of what they could still become, and they sharpen as the picture fills in.

## Editor Parameters 
- Kernel Size (2 to 16) is the size of the squares
- Overlap (1 to N−1) is how many columns or rows two neighbours must share.
- Symmetry (1 to 8) adds rotated and mirrored copies
- Periodic Input treats the input as tileable, so patterns can wrap around its edges 
- Duplicates decides how repeated patterns are weighted: WeightByFrequency makes common patterns show up more often, while Uniform makes all patterns equally likely

- Output Width and Output Height set the size of the generated image in pixels
- Periodic Output makes the result tile seamlessly

- Heuristic is the order the picture gets built in
- MinimumEntropy always fills the most constrained cell first
- BreadthFirst grows outward from the start in rings
- DepthFirst snakes away along a path and then fills in the gaps
- Seed controls the randomness, so the same seed gives the same picture every time
- Randomize Seed picks a new seed on each run
- Max Attempts is how many times it may restart before giving up

- Pixels Per Unit controls how big the result appears in the scene
- Show Superposition turns the blurry “still deciding” preview on or off while animating
- Undecided Color is the colour of empty cells when that preview is off
- Generate On Start makes it generate automatically when you press Play
- Animate lets you watch it build step by step, and Steps Per Frame controls how fast that goes
>>>>>>> b03f46981d27398bfb791418edde7d15a5df3bdf

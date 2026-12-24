What can the chest camera do and where does it stop?

While the window is open the camera can **circle the chest**, always aimed at its middle, to check colours and how attached items line up. It needs **no admin rights** and is not the game's `freefly` cheat. The player stays where they are.

| Input | Action |
|---|---|
| **A / D** (or Left / Right arrow) | Circle left / right around the chest |
| **W / S** (or Up / Down arrow) | Circle up / down (look from above or from lower) |
| Hold **right mouse** + move the mouse | Circle with the mouse (start the drag outside the window) |
| **Mouse wheel** (outside the window), **E / Q** | Zoom in / out |
| **Shift** | 3x faster |
| **F** | Back to the normal game camera |

* Zoom goes from **1 m** to **5 m** away from the chest (measured from its nearest side, edge or corner; setting *Camera Max Distance*, 3 - 10 m), so it can't be used to scout the surroundings. **1 m is a hard limit**: the camera never gets closer to the chest or inside it.
* The camera **stops** where it would hit something: it only moves to spots with a free view of the chest, 30 cm of free space around it and above the terrain. Circling into a floor, wall or ceiling simply stops there, like against a wall. It also doesn't look up at the chest from far below.
* The normal camera is left alone until the first camera input, and the camera starts from where the game camera is (moved up or closer to the nearest free spot if that one is blocked). If there is no free spot at all (a chest in a tiny room), you get a message and the normal camera stays.
* Letters typed into the hex or search box don't move the camera. Click out in the world to give the keyboard back to the camera.
* The game's own free fly (admin) takes priority: while it is active this camera stays out of the way.
* Closing the window (**Esc** / **X**) returns to the normal camera. Turn the whole feature off with *Free Camera* = false.

Attached items are purely visual: only the meshes are copied, so they cannot be picked up, hit or collided with, and cost nothing on the network.

![Your games. Dialed in.](docs/hero.png)

DialedIn finds your games, picks graphics settings that suit your PC, and applies them. You can undo every change.

### [Download DialedIn for Windows 10 and 11](../../releases/latest)

It's free, and it installs without admin rights.

> **This is a beta.** So far it has only been run on one real PC. Laptops and other graphics cards have only been simulated. If something looks wrong on yours, please open an issue.

![The games you already play](docs/games.png)

DialedIn finds games from Steam, Epic, Xbox, Riot, GOG and Roblox, and you can add others by hand. Many Unreal Engine games are set up for you too.

![See your real FPS](docs/fps.png)

When you turn on FPS measuring, DialedIn learns from how each game runs. It lowers settings your PC couldn't keep up with, and raises them when there's room.

![Every setting, picked for you](docs/control.png)

## Also inside

- **Smoothest or Best looking:** choose what matters more for each game.
- **Live readings** for temperature, processor, graphics card and memory.
- **Crash history** that shows sudden shutdowns and graphics driver hangs from the last 14 days.

## What it doesn't do

It can't make your hardware faster, so it doesn't promise a number of extra frames. It doesn't overclock, edit game code, or add an overlay.

## Questions

**Why does Windows warn me about an unknown publisher?** The app isn't signed yet, because signing usually costs money. The full source code is on this page, so you can read it or build the app yourself.

**Why does Measure real FPS ask for permission?** Windows only shares frame times with administrators. A small helper reads them and closes when DialedIn does. It doesn't touch the game.

**Does it send my data anywhere?** No. When it opens, it asks GitHub for the newest version number. Your settings and history stay on your PC.

**How do I undo changes?** Press **Undo all changes** on a game's page. The uninstaller can also put every game back.

## Build it yourself

You don't need to install anything. In PowerShell, from the `src` folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The app and installer appear in the main folder.

## Credits

The pictures on this page show the real app with an example PC and example numbers. Your results will be different.

DialedIn is an independent project. It isn't made, sponsored or endorsed by any of the game companies shown. Game names, logos and artwork belong to their owners.

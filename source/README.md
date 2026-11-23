# Building the replacement DLL

Use PowerShell 7, the .NET 10 SDK and a clean Windows installation of Steam build 26326487. From the repository root, run the following with your game folder.

```powershell
$game = 'C:\Steam\steamapps\common\Pillars of Eternity II'
.\source\Build.ps1 -GameRoot $game
.\source\Test.ps1 -GameRoot $game
```

The build compiles the interface in `src` against the game's managed libraries, copies its types into `Assembly-CSharp.dll`, and connects the conversation and options methods to the interface. The assembly editing libraries in `source/tools` are development dependencies.

The test script checks the dialogue logic, validates the backup hash and compares the modified assembly against the stock game. For a release archive, include the repository's top-level `PillarsOfEternityII_Data`, `Backup` and `readme.md`.

Corner geometry regression without launching Unity

Run from the project directory:
dotnet run --project VerificationTools/CornerGeometry/CornerGeometry.csproj --configuration Release

Requires .NET 9 SDK or newer and Unity 6000.3.10f1 managed assemblies.
Override UnityManagedPath if installed elsewhere. This compiles the actual
Geometry.cs and authoring definition sources, not a translated algorithm.
It does not launch Unity, change scenes/prefabs, or rebuild the game Player.

85 checks cover five non-floor boundary directions, two slab thicknesses,
touching and shallow overlap, reversed priorities, exterior shell retention,
coincident blocks, authored Interior preservation and floor ownership.

The previous per-face opening algorithm fails the first corner test.
The corrected shared-shell-opening algorithm passes all 85 checks.
This validates geometry data only. Camera rendering, Physics, actual TCP
and the user's pictured arrangement require a subsequent Unity Play test.

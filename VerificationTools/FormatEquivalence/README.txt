Whitespace-only formatting check without launching Unity

Run from the project directory (cmd):
dotnet run --project VerificationTools/FormatEquivalence/FormatEquivalence.csproj -c Release -- verify main

verify <git-ref> parses every tracked Assets/**/*.cs before (<git-ref>) and after (working tree)
and fails if any token, comment or preprocessor directive differs. It runs three symbol sets
(UNITY_EDITOR + UNITY_6000_6_OR_NEWER, UNITY_EDITOR only, none) so both #if branches are covered.
PASS means the change is formatting only; it does not compile against Unity or run any game check.

format <files...> applies the repository style (see .editorconfig) to the given files.
Assets/Editor/PrefabForge is excluded because it is an externally installed file.

Requires .NET 8 SDK or newer. The first run downloads Microsoft.CodeAnalysis from NuGet.

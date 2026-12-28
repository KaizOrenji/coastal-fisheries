# Coastal Fisheries V0.2 — original candidate, Meitou 0.53

This experimental release extends V0.1 but does not replace its archived files. It is not game-tested. Use a disposable save only. Do not mix the V0.1 and V0.2 packages, and do not load a V0.1 test save with V0.2: internal save record version changed.

## New in V0.2
- Three originally modelled static accessories (rod, scoop net, wicker pot). Distinct icons, original 256x256 DDS palette and 128x128 normal map, original native OGRE meshes. No donor assets or code included. Reimport of each native mesh verified exact bounds and triangle counts, zero degenerate/duplicate faces and non-manifold edges. Rod 1,892 triangles, net 2,300, pot 5,588. All grounded to Z=0.
- Net and fish pot now create distinct non-colliding ground item props beside the worker through documented GroundItems.Place. The visual props are temporary, have zero value and are not usable kits. Collection/expiry/cancellation removes them by record/position; losing a placed prop prevents catch. Orphan visuals swept on bounded cadence; persistent pot placement stores position and verifies exact item record after reload. These are **visual props on the bank**, not physical underwater simulation; placement, pickup behaviour and appearance still need actual game checks.
- Six cooking recipes (previous 3, plus marsh rice bowl, green shore bowl, and coastal travel ration). Four research nodes, two craft stations. All original 20 FCS records without overrides. Vanilla foods/ingredients/assets referenced only; no original game files distributed.

## Economy and recipes
Native effective vanilla reference: Thinfish 20 nutrition/600 value, Grand Fish 30/600, Dried Fish 40/600. Riceweed 25 cats, Greenfruit 60, Cactus 30, Water 50, Wheatstraw 40; Cooked Vegetables 50 nutrition/150 value, Foodcube 150/300, Dustwich 140/300. Values are record base values, not verified market price. Recipes should not be a profit multiplier, and fish can of course be eaten or traded raw.

| Recipe | Inputs | Nutrition | Value |
|---|---|---:|---:|
| Saltless Dried Strips | 2 thin fish | 40 | 300 |
| Brackish Root Broth | thin fish, 2 cactus, water | 28 | 350 |
| Shorekeeper Meal | large fish, 2 cactus, water | 38 | 460 |
| Marsh Rice Fish Bowl | thin fish, 4 riceweed, water | 44 | 420 |
| Green Shore Bowl | thin fish, 3 greenfruit, water | 42 | 440 |
| Coastal Field Ration | 2 dried strips, 3 wheatstraw, water | 85 | 500 |

These ingredients provide alternatives across agricultural biomes without hard-coding named map regions or fabricating biome assets. Habitat validation uses actual water-bed depth and rejects unknown/acidic water. A shared five-fish maximum local cell stock regenerates one fish every five game hours; solo-oriented global daily quota 10 units. Save ledger persists quota/cells; clocks that reverse disallow catch. Net/rod require active stationary workers with held gear and suitable health status. Items are delivered only with inventory room; no passive fish stockpiles. Raw fish prices are already high relative to meals: the capped stock is deliberate.

## Build
Requirements: Windows; installed lawful Kenshi data; local upstream-compatible Kenshi ModKit serializer; Blender 5.3 with Kenshi IO Tools; Python with Pillow; pwsh with Roslyn assemblies; official Meitou 0.27 reference DLLs. No third-party mod files required. This is a source project; generated game assets and assemblies are excluded from source-control.

1. Set environment variables KENSHI_DATA to the installed Kenshi data folder and KENSHI_MODKIT to your local serializer folder.
2. Run Blender headless CPU: blender -b --factory-startup --threads 2 --python-exit-code 1 --python build_props.py
3. Run Python build_textures.py then build_fcs.py. The FCS generator verifies native references/asset paths and roundtrip.
4. pwsh -NoLogo -NoProfile -File Test-Ledger.ps1
5. pwsh -NoLogo -NoProfile -File Compile-Against-Official.ps1 -ReferenceDirectory "<official Meitou v0.27.0 DLL directory>" -Emit
6. Copy the produced CoastalFisheries.dll to Candidate/CoastalFisheries alongside its .mod, meitou.json and assets. Never distribute reference DLLs, native game assets, donor assets or local credentials.

## QA status
29 standalone assertions tested stock, quota, clock and save-data; official metadata compile passed, 20-record FCS roundtrip passed. The graphical client and real-world movement are not tested; see V0.2.1 managed integration below. No executable plugin was loaded into a live game, no mod installed.
Physical placement uses public GroundItems.Place and cleanup checks; Native visual presentation remains unverified; staged save/reload of a pot is now verified in the managed synthetic fixture below. 
Native persistent AI fishing jobs and new character animations remain out of scope for this release. The public job offer API requires a completed owned building; these manual ground equipment props are not buildings. Existing crafting stations use native crafting animation references. User can manually assign equipment and start activities with inventory right-click, not an automated job list. A future building-based fishing job requires actual movement and animation tests. No claim is made that this candidate has a tested Workshop install.

## Sources
Original inspiration sources (no code or assets used): Simple Fishing Workshop id 1393506120; Fishing Plus Fish Stew 2761967224; Fishing MOD 1432146104; Vanilla-style Fishing 3549662031; TrueWater 3791463327. Meitou official v0.53.0 source references: https://github.com/VlcekM/MeitouClient/tree/v0.53.0 ; documentation https://github.com/VlcekM/MeitouClient/blob/v0.53.0/docs/modding.md ; world objects and GroundItems API https://github.com/VlcekM/MeitouClient/blob/v0.53.0/src/Meitou.Simulation/Items/GroundItems.cs . All third-party libraries are external prerequisites only. No project licence selected pending owner choice.
## V0.2.1 reliability update / 28 December 2026
No balance, recipe, geometry or texture changes. All nine package files other than the manifest and engine assembly remain unchanged.
- Reproduced on V0.2: an unreadable internal data version causes the official 0.53 ModHost to overwrite the 144-byte section envelope with the 64-byte empty state, losing stock/quota/pot history. The first orphan sweep also deletes an existing pot prop in that world. A trailing unexpected byte was accepted and silently trimmed.
- Fixed: preserve the entire unreadable internal payload, refuse fishing and automatic cleanup for that world until the state is repaired, and reject (while preserving) trailing data. The valid V2 save schema stays unchanged; an old V1 payload is not converted. A malformed *outer* Meitou envelope is an engine-level limitation.
- 29 pure ledger assertions; two clean builds against official Meitou 0.53 managed references; 17 managed checks. The native host opens the 20 FCS records, captures and reloads a synthetic quota/stock/pot state without differences, reproduces exact-byte preservation and prop retention on invalid data. A fictional synthetic neutral bank uses native ItemUse, inventory and ground items: acidic water rejected, delayed rod catch and bait consumption, two net fish, pot placed and premature retrieval refused, full native synthetic save/reload restores physical pot prop and allows exactly one completed catch, with no duplicate upon repeat. No game client, actual terrain, player save, GUI or GPU. No actual mesh display or weather navigation verification.

## Reproduce the managed QA (source-only)
The native assets and FCS can be rebuilt from original authoring scripts above; the regression harness accepts a completed staged package, without installing it. Use the complete official managed runtime directory rather than the compile-only subset. Save output must not already exist. PowerShell from this source directory:

```powershell
$refs = 'C:\path\to\official\Meitou-0.27.0'
dotnet build CoastalFisheries.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
pwsh -NoLogo -NoProfile -File ./Test-Ledger.ps1
dotnet build ManagedVerification/Verification.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
$env:MEITOU_DATA_DIR = Join-Path (Get-Location) 'out/isolated-data'
Copy-Item -LiteralPath './out/bin/CoastalFisheries/release/CoastalFisheries.dll' -Destination './Candidate/CoastalFisheries/CoastalFisheries.dll'
dotnet ./out/bin/Verification/release/Verification.dll $refs 'C:\path\to\Kenshi' './Candidate/CoastalFisheries' './out/synthetic-save'
```
The intentional malformed-save warning is expected during QA. No logs, engine binaries, actual game data or saves distributed in this source-only snapshot.
## 0.2.2 local Meitou 0.27 compatibility candidate
The historical 0.53 version is preserved separately. The same production C# compiles cleanly against exact installed 0.27.0 managed DLLs. Only package manifest/API pin (API 2, `=0.27.0`) changed; original FCS and assets remain byte-identical to 0.2.1. The FCS description is historical and does not determine compatibility. All 17 managed synthetic fixture checks repeated successfully on 0.27.0 (native load, quota/stock and pot save/reload, invalid data preservation, acidic water refusal, delayed rod, net and one-time persistent pot collection). No actual graphical client or real save, and no package installed. Use a disposable save before normal gameplay.
## 0.2.3 (Meitou 0.27.0) balance/reliability check
Five reproduced defects fixed; equivalent FCS/data/assets, no price/cadence change. 26/26 native fixture checks and 29/29 pure ledger assertions; see AUDIT-0.2.3.md for measured native market and cadence, no graphical game test. Test-Cadence.ps1 runs the independent 72-hour benchmark. Save V2 kept for internally consistent states.

## 0.2.4 local native interaction candidate
Restores strict runtime identity for the first uniquely observed reloaded fish pot. Its sidecar bytes, save V2 schema, all economy and assets remain intact. 50 native checks (including genuine inventory quick-move, simultaneous workers and actual craft station creation), 29 pure ledger checks and 5 cadence scenarios pass. See AUDIT-0.2.4.md for proof and private live acceptance plan; no graphical gameplay test, installation or publication.

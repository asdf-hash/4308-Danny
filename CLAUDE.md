# Ski Safe with Pip

Kids' ski-safety game (ages 4–10, tiers Little 4–7 / Big 8–10). Unity **6000.6.7f1**, URP. Main target: **WebGL on itch.io** (phone, tablet, desktop); Android APK second. Languages: **en** (always complete), **fr**, **zh-Hans** (fall back to en).
Full plan: `/home/danny/.claude/plans/how-to-make-gearing-gleaming-cupcake.md` (milestones 1a/1b/1c, then lift, Help!, ...).

The user prefers very terse replies.

## Layout
| Path | What |
|---|---|
| `Assets/Personal/Scripts/SlopeSmart/` | Lesson 1 **Gear Up** (works) + old Slope Smart lesson (off: `enableSlopeLesson = false`). Namespace `SlopeSmart`, in Assembly-CSharp. `SlopeSmartGame.cs` is split onto `LessonBase` in 1c, not before. |
| `Assets/Personal/Scripts/SkiSafe/` | Shared systems, asmdef `SkiSafe`, namespace `SkiSafe` (auto-referenced, so Assembly-CSharp can use it). |
| `Assets/Personal/Scripts/SkiSafe/Editor/` | asmdef `SkiSafe.Editor`, namespace `SkiSafe.EditorTools`. |
| `Assets/Personal/Editor/` | Scene builders (Assembly-CSharp-Editor). |
| `Assets/Personal/Tests/EditMode/` | asmdef `SkiSafe.Tests.EditMode` (NUnit). |
| `Assets/Personal/Localization/strings.csv` | **The** string table (edit this). |
| `Assets/Personal/Fonts/` | Put `NotoSansSC-Regular.ttf` here (OFL); subset is generated next to it. |
| `Tools/` | `compile-check.sh`, `run-editmode-tests.sh`. |

## Shared systems (`SkiSafe`)
- **Log** (`Core/Log.cs`): `Log.Info/Warn/Error(area, msg)` → `[SkiSafe] area: msg`. `Log.State(area, from, to)` for **every** state change; it also feeds the overlay.
- **DebugOverlay** (`Core/DebugOverlay.cs`): auto-created, hidden. Toggle F1 / backquote, or hold 3 fingers 1.5 s. Shows scene, profile, language, speech backend, `DebugInfo.Set(key, value)` lines, FPS, last log lines.
- **Profile** (`Profile/`): `ProfileStore.Default` = all kid profiles in `persistentDataPath/profiles.json` (`.bak` kept, `.corrupt` on bad file). Profiles are identified by `ProfileAvatar` (animal + colour, unique per device), no typed names. `ProfileData` holds tier, textOn, language, stars, unlocks, outfit, skinTone, lostRule. JsonUtility: public fields only; add fields with defaults, never rename/reorder enums. WebGL: `WebGLStorage.Flush()` (jslib `FS.syncfs`) after every save. **Save code**: `SaveCode.Encode/TryDecode` = `SKI1-` + base64url(JSON + FNV checksum); `ProfileStore.ImportCode` replaces all profiles. No compression (WebGL lacks native zlib). `AgeTierRules` = choices 2/4, text default, scale.
- **Localization** (`Localization/`): `Loc.Get(key)`, `Loc.Format(key, args)`, `Loc.Current` (+ `Loc.Changed`). CSV columns `key,en,fr,zh-Hans,notes`; `#` rows are comments; `\n` in a cell = line break; placeholders `{0}` must match en. On CSV import, `LocTableBuilder` writes `Resources/SkiSafe/LocTable.asset` (never edit it) and `CjkFontSubsetter` writes `Localization/cjk_charset.txt` and bakes `Fonts/NotoSansSC-Subset SDF.asset` (static TMP font, source font not shipped). Menus: **Ski Safe > Rebuild Localization / Rebuild CJK Font Subset**. Chinese shown outside the table (e.g. 中文 on the language switch) must be added to `LocCharset.FixedChinese`. `LangInfo.NativeName` = English / Français / 中文 (no flags). Every new UI string or spoken line goes in the CSV first.
- **Speech** (`Speech/`): `Speech.Say(text)` / `SayKey(key)` speaks in `Loc.Current`, raises `Speech.Subtitle(text, voiced)`; the subtitle UI must show the line when text is on **and always when `voiced` is false**. Backends: WebGL `WebGLSpeech` → `Plugins/WebGL/SkiSafeSpeech.jslib` (waits for `voiceschanged`, prefs fr-CA→fr, zh-CN→zh, first touch/click unlocks iOS speech); Android `AndroidSpeech` (JNI TextToSpeech); editor = `SubtitleSpeech`. Inject a backend with `Speech.Backend = ...` in tests.
- **Instructor** (`Characters/Instructor.cs`): `Instructor.Spawn(skier_2 prefab, spot, kidScale)` (× `AdultScale` 1.45); `Instructor.Current`. `Say(lineId[, done])` = Little tier: clip at `Resources/SkiSafe/Voice/<lang>/<lineId>` if present, else `Speech.Say` in `Loc.Current`; subtitle; head nod + mouth while talking. `Explain(lineId, retry)`. `Cue(target[, lineId])` = `Glow.On` + partial turn (`turnShare`) + arm point; `ClearCue()`. `SetHome()` after placing. Unscaled time throughout.
  - **Arm IK** (`InstructorArmIK`): Animation Rigging (`com.unity.animation.rigging` 6.6.0) built at runtime: `RigBuilder` on the Animator, one `Rig` with a `TwoBoneIKConstraint` per arm. skier_2 arm chain: `H.X` (shoulder) → **`hand.X` (upper arm) → `hand_2.X` (forearm) → `fingers.X`** (X = L/R); also `head`, `mouth`. Arm on the target's side is used.
  - **Glow** (`Characters/Glow.cs`): `Glow.On(t)/Off(t)` = emission pulse on instanced materials, originals restored.
- **PipMascot** (`Characters/PipMascot.cs`): add to Pip's root; `Cheer()` / `Sad()` only (no instructions). Re-parents children under "Reaction Pivot" so lesson code can keep moving the root; flippers found by name `FlipperL/R` (optional). In 1c, `SlopeSmartGame.AnimatePip` must stop overwriting flipper rotations while a reaction runs.
- **Stars** (`Rewards/`): `StarRules.Compute(firstTryRight, questions)` = all → 3, ≥ half → 2, else 1 (min 1, no questions → 3). `StarTally.Record(round)`. `Stars.Award(lesson, stars)` keeps the best in the active profile, 3 stars unlocks `StarRules.UnlockFor(lesson)` = `reward.<lesson>`, saves. `StarsDisplay` (UI) = 3 star icons, no numbers.
- **FreezeAndChoose** (`Choice/`): `ChoiceRound(right, distractors, tier)` = pure logic (2/4 options from `AgeTierRules.ChoiceCount`, shuffled; `Pick(id)` → Right/Wrong/Ignored; `RightFirstTry`, `WrongPicks`). `FreezeAndChoose.Show(round, questionKey, highlights, onDone)` sets `Time.timeScale = AgeTierRules.FreezeTimeScale(tier)`, glows highlights, instructor asks; wrong → grey + `Instructor.Explain(option.explainKey)` → retry; right → restore time, `onDone(round)`. Static `FreezeAndChoose.Picked` event (Pip reactions).
- **Parent** (`Parent/`): `SettingsPanel.OpenWithGate()` → `ParentGate` (keypad): **parent PIN** (`ParentPin`, 4–6 digits, salted SHA-256 in `SaveFile.parentPinHash/Salt`, travels with the save code). First use = create PIN (typed twice); "Forgot PIN?" = `GateProblem` (12–19 × 12–19) then set a new PIN; settings has Change PIN → settings: player view/switch, tier (`AgeTierRules.Apply` also resets text default), text on/off, language (`ActiveProfile.SetLanguage`), lost rule (`LostRules.Ids`, CSV `lost.rule.<id>` + `.name`), skip level (`SettingsPanel.SkipLevelRequested` event; button disabled with no listener), reset progress / delete player (tap twice), `SaveCodePanel` (copy / paste + import twice).
- **UI** (`Ui/`): `UiKit` = code-built uGUI (1080×1920 portrait reference, auto-size wrapping legacy `Text` with LegacyRuntime font until 1c moves to TMP + CJK fallback). `UiSprites` = procedural rounded/circle/star. `SubtitleBar` auto-created by the instructor (`ShouldShow(textOn, voiced)`). `ActiveProfile.Tier/TextOn` default to Big / text on when no profile.
- **Dev scene**: `Assets/Personal/Editor/InstructorDevSceneBuilder.cs` → `Scenes/Dev Instructor.unity` (not in Build Settings; untick **Slope Smart > Play From First Build Scene** to play it). `Dev/DevInstructorDemo.cs` buttons: cue/point, talk, explain, Pip cheer/sad, freeze & choose, stars, tier, settings.
- Still to come (1c): LessonBase, Gear Up on the instructor/stars/freeze, map hub, TMP UI with the CJK fallback, first WebGL build.

## Scene-builder pattern (no hand-edited scenes)
Every scene is generated by an editor builder like `Assets/Personal/Editor/GearUpSceneBuilder.cs`:
- `[InitializeOnLoad]` static class; `const string Version = "lodge-2"` and an `EditorPrefs` key. On `EditorApplication.delayCall` it rebuilds when the scene file is missing or the stored version differs (skipped in batchmode / play mode).
- **Bump `Version` whenever the builder changes** so the user's editor rebuilds on next recompile.
- Menu item to force a rebuild (with a confirm dialog). Refuses to run if the scene is open with unsaved edits; steps out and reopens it otherwise.
- Builds into a new additive scene, saves with `EditorSceneManager.SaveScene`, adds it to build settings, logs `ok:` / errors with a grep-able prefix.
- Runtime components find their anchors by name ("Skier Spot", "Pip Spot"...), so builders create named empty transforms.

## Compile and test
- **Compile check** (works with the editor open): `Tools/compile-check.sh`. Uses Unity's bundled Roslyn (`Editor/Data/NetCoreRuntime/dotnet` + `DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll`) against `Library/ScriptAssemblies` and `Editor/Data/Managed/UnityEngine/*.dll`; compiles SkiSafe runtime three times (UNITY_EDITOR, UNITY_WEBGL, UNITY_ANDROID), then the editor and test assemblies (Animation Rigging DLL from `Library/ScriptAssemblies`, or built from the editor's built-in package source if Unity has not compiled it yet). Silent `== name` lines = clean. It does not cover Assembly-CSharp / Assembly-CSharp-Editor (SlopeSmart, scene builders); for that, let Unity recompile and read the log.
- **Edit-mode tests**: `Tools/run-editmode-tests.sh` (batchmode; **Unity must be closed**, ask the user). If Unity is open, say tests were not run and compile-check only.
- **Logs**: editor open → `Logs/Editor.log` (project-relative; `~/.config/unity3d/Editor.log` only points there) (grep `\[SkiSafe\]`, `error CS`, `Exception`). Batchmode → the `-logFile` you pass. Player (WebGL) → browser console.
- Batchmode one-off: `Unity -batchmode -nographics -projectPath . -executeMethod SkiSafe.EditorTools.LocTableBuilder.Rebuild -quit -logFile <file>`.

## Working rules
- **Claude can't see or play the game.** The human checks feel, looks, poses, voice, gyro, layout and reports back. Claude relies on logs, tests and (optionally, end of milestone) headless WebGL screenshots.
- **Never hand-edit `.unity`, `.prefab` or `.asset` YAML.** Build with C# builders; generate assets with editor scripts.
- **Small files**: under ~400 lines, one class per file (existing SlopeSmart files are exceptions until the 1c split).
- **One milestone per session** (1a, 1b, 1c are separate). Commit before and after; a bad session is reverted, not patched. Ask before committing.
- After every change: compile check, then Editor.log for `[SkiSafe]` lines and exceptions; run edit-mode tests when Unity is closed.
- Tests must cover: profile save/load, multi-profile, save-code round trip, loc table (every key has en; missing fr/zh-Hans = warnings; every Chinese char in the font subset), stars, lesson state flow, tier settings.
- **Flag, don't fake**: pose/IK looks, real art, device testing, final FR/zh wording, instructor safety review, legal sign-off.
- No resort names/logos, no data collection, no analytics, no ads. No typed text from kids.

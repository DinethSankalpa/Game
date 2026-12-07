# AGENTS.md: rules for working on Subject 22

These rules apply to **everyone who changes this repository**: teammates and AI coding agents
(Claude Code, Codex, Copilot and others). Read this file before you start, and follow it for
every commit and pull request.

Setup instructions are in [READ_ME_FIRST.md](READ_ME_FIRST.md). The required tools and Asset Store
packs are in [REQUIREMENTS.txt](REQUIREMENTS.txt). The agreed map is in [Docs/MAP_LAYOUT.md](Docs/MAP_LAYOUT.md).
Everything built so far, and how to use it, is in [Docs/PROGRESS.md](Docs/PROGRESS.md).
**What to work on next, with priorities, is in [TODO.md](TODO.md).** Known bugs are in [Docs/BUGS.md](Docs/BUGS.md).
The generated world (Subject 22 > Build Steps), the controls and the pitfalls are in [Docs/GENERATED_WORLD.md](Docs/GENERATED_WORLD.md).

---

## 1. Project facts

| | |
|---|---|
| Engine | **Unity 6000.6.11f1** only. Opening the project in another version may upgrade or re-import it. |
| Render pipeline | URP (HDRP is installed but not used) |
| Input | **Input System only**. Read input from `Keyboard.current` / `Mouse.current`; the old `Input` class doesn't work. |
| Play mode | **Domain reload is off**. Static fields keep their values between Play sessions, so reset them in a method marked `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`. |
| Main scene | `Assets/Scenes/SampleScene.unity` |

## 2. Where things go

- All of our own work lives under `Assets/_Project/`:
  - `Scripts/<Area>/`: runtime code, in namespaces `Subject22.<Area>` (for example `Subject22.Items`)
  - `Editor/`: editor-only tools and builders (namespace `Subject22.EditorTools`)
  - `Data/`: ScriptableObject data, such as items in `Data/Items/`
  - `Blockout/`, `Islands/`: generated meshes, materials and terrains
- Don't put our own files inside third-party pack folders, and don't edit pack files. If a pack
  needs a fix, write it down in the PR (see section 5), because pack folders aren't committed.
- Scene objects made by the **Subject 22** menu builders (Island blockouts, bridge, bunker) are
  rebuilt by running the builder again. Change the builder code rather than hand-editing what it
  made, or your edits will be lost on the next rebuild.

## 3. Git rules

### Branches
- **Never commit directly to `main`.** Work on a feature branch and merge it through a pull request.
- Name branches by what they do: `feature/<short-name>`, `fix/<short-name>`.
- Pull the latest `main` before starting a new branch.

### Commits
- Commit small, related changes together, with a message that says **what changed and why**
  (for example `Add inventory, items and pickups`). Don't use messages like `update` or `fix stuff`.
- **Always commit `.meta` files** together with the file or folder they belong to. A missing
  `.meta` file breaks references for everyone else.
- **Save the scene in Unity before committing** (Ctrl+S). Unsaved changes aren't in the file.
- **Don't commit files that only changed their line endings.** Check with `git diff`; if a file shows
  no real change, leave it out. (`Assets/TutorialInfo/*` and
  `ProjectSettings/Packages/com.unity.probuilder/Settings.json` often do this.)
- Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, build output, or the `.csproj` and
  `.sln` files. They are generated and already ignored.
- Never commit passwords, API keys or other secrets.

### Large files (Git LFS)
- Git LFS must be installed (`git lfs install`). Terrain data (`*Terrain*.asset`), images, models,
  audio and other large binary files go through LFS automatically (see `.gitattributes`).
- If you add a new kind of large binary file, add its pattern to `.gitattributes` in the same PR.

### Scenes
- Only **one person edits `SampleScene.unity` at a time**. Unity scene merges are painful. Tell
  the team before you start editing it, and push soon after.

### Push
- Commits stay on your computer until you **push**. Push your branch so the team can see your
  work: `git push origin <branch-name>`.

## 4. Third-party assets

- Asset Store packs are **not committed** (they're too large). Each teammate downloads them.
- When you add a **new** pack or downloaded asset, in the same PR you must:
  1. Add its folder (and the folder's `.meta`) to the third-party section of `.gitignore`.
  2. Add it to section 2 of [REQUIREMENTS.txt](REQUIREMENTS.txt) with its folder and link.
  3. List it in the PR description with its link (see section 5).
- Only use assets whose licence allows use in this game. Free Asset Store assets are fine.
  For anything from another site, check the licence and put it in the PR.
- If you had to fix a pack to make it compile or work (for example an API that Unity 6 removed),
  describe the exact fix in the PR so teammates can apply it too, because the pack folder isn't
  committed.

## 5. Pull request rules

Every pull request description **must** include the sections below. The template in
[.github/pull_request_template.md](.github/pull_request_template.md) fills them in for you.

1. **What changed**: a short list of everything the PR does: features, fixes and builder changes.
2. **Why**: the reason or the GDD / [Docs/MAP_LAYOUT.md](Docs/MAP_LAYOUT.md) part it implements.
3. **How to test**: the steps a teammate follows in Unity to see it working (which menu to run,
   which keys to press, what should happen).
4. **Screenshots or a short video** for anything visible in the game or the editor.
5. **Downloaded assets** (**required whenever any asset was downloaded or imported**). For each one:
   - Name
   - **Link** to where it was downloaded (Asset Store page or other site)
   - Folder it was imported into
   - Licence (for example "Asset Store free" or "MIT")
   - Whether it's committed or gitignored (teammates must download gitignored ones)
   If nothing was downloaded, write **"None"**. Don't leave the section out.
6. **Pack fixes**: any change made inside a gitignored pack folder, with exact steps. Write
   "None" if there weren't any.
7. **Known issues / follow-ups**: anything unfinished or that needs another PR.

Also:
- **Update [Docs/PROGRESS.md](Docs/PROGRESS.md)** and tick the task in [TODO.md](TODO.md) in the same PR when you add or change a system, tool or
  map area, so it always describes the current project.
- Keep each PR about one topic. Split unrelated work into separate PRs.
- The project must compile with **no errors** and the main scene must enter Play mode before you
  open the PR.
- Ask at least one teammate to review before merging. Don't merge your own PR without a review.

## 6. Extra rules for AI agents

- Follow every rule above. In particular, **only commit, push or open a pull request when the
  person you're working with asks you to**, and never commit or push to `main`.
- When you open a PR, fill in every section of the template. List every asset you downloaded, or
  told the person to download, with its link in **Downloaded assets**.
- Generate `.meta` files for new files and folders if Unity hasn't imported them yet, and make
  sure their GUIDs are unique.
- Check that the code compiles before committing. Unity 6 removed some old APIs
  (`GetInstanceID`, `EndNameEditAction`, lowercase `EventType` members), so don't use them.
- Don't hand-edit binary files (terrain `.asset` files are binary). Change them in Unity or
  through the editor builders.
- Tell the person plainly what you did and didn't verify. If something was only compiled and not
  run in Unity, say so.

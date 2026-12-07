# READ ME FIRST: Setting up this Unity project

> **Project documents**
> | File | What it's for |
> |---|---|
> | [READ_ME_FIRST.md](READ_ME_FIRST.md) | Setting up the project (this file) |
> | [AGENTS.md](AGENTS.md) | Team rules: branches, commits, PRs (for people and AI agents) |
> | [TODO.md](TODO.md) | **What to do next**, with priorities for the deadline |
> | [REQUIREMENTS.txt](REQUIREMENTS.txt) | Unity version, Asset Store packs, model credits |
> | [Docs/PROGRESS.md](Docs/PROGRESS.md) | Everything built so far and how to use it |
> | [Docs/GENERATED_WORLD.md](Docs/GENERATED_WORLD.md) | The generated world: build steps, verifier, controls, pitfalls |
> | [Docs/BUGS.md](Docs/BUGS.md) | Bug log (open and fixed) |
> | [Docs/ASSETS_NEEDED.md](Docs/ASSETS_NEEDED.md) | Models and packs still needed |
> | [Docs/MAP_LAYOUT.md](Docs/MAP_LAYOUT.md), [Docs/WORLD_LAYOUT.md](Docs/WORLD_LAYOUT.md) | The agreed map and the generated layout |

To keep the repository small, it **does not include the third-party Asset Store packs**
(about 7 GB). You download them yourself from the Unity Asset Store. They are all free.
Setup takes about 15–30 minutes, depending on your internet speed.

Everything you need to install is listed in **[REQUIREMENTS.txt](REQUIREMENTS.txt)**.

---

## Step 1: Install the tools

1. Install **Unity Hub**: https://unity.com/download
2. In Unity Hub, open **Installs > Install Editor** and install **Unity 6000.6.11f1**.
   Use this exact version. A different version may re-import or upgrade the project.
   > Tip: if your C: drive is small, set the install location to another drive first in
   > Unity Hub **Settings > Installs**.
3. Install **Git**: https://git-scm.com/downloads (Git LFS is included).
4. Turn on Git LFS once, from any terminal:
   ```
   git lfs install
   ```

## Step 2: Clone the repository

```
git clone https://github.com/DinethSankalpa/Game.git
```

Some images and models are stored with Git LFS. They download automatically during
the clone, as long as you completed Step 1.4.

## Step 3: Add the project to Unity Hub (don't open it yet)

1. In Unity Hub, go to **Projects > Add > Add project from disk**.
2. Select the cloned `Game` folder.
3. Open it. **The first open takes several minutes** while Unity builds the `Library` folder.

You may see pink materials, missing objects or warnings in the scene at this point.
**This is expected**: the Asset Store packs aren't imported yet.
If Unity offers to open in **Safe Mode**, choose **Ignore**.

## Step 4: Download the Asset Store packs

For **each of the 7 packs** listed in [REQUIREMENTS.txt](REQUIREMENTS.txt):

1. Open the link in your browser, sign in with your Unity account, and click
   **Add to My Assets**.
2. In Unity, open **Window > Package Manager**.
3. In the left sidebar, select **My Assets**.
4. Find the pack, click **Download**, then **Import**.
5. In the Import window, keep everything ticked and click **Import**.

**Important:**
- **Don't move or rename the imported folders.** The scenes find these assets by the
  IDs in the original packs, and those IDs only match the original files.
- If the import window warns that the pack **overrides project settings** (Flooded
  Grounds may do this), choose the option that imports the assets **into this
  project**. Don't switch to a new project or replace the project's settings. In
  the file list, you can untick the `ProjectSettings` entries.
- The *Terrain Tools Sample Asset Pack* is about 1.6 GB and *Hills, Mountains and
  Lakes* about 1.7 GB, so expect those downloads to take a while.

When you're done, the `Assets` folder should contain:

```
Assets/
  ALP_Assets/
  Flooded_Grounds/
  Grass And Flowers Pack 1/
  IgniteCoders/
  kawetofe_Assets/
  TerrainSampleAssets/
  Wizards Code/
  Scenes/            <- our work (in the repo)
  ...
```

## Step 5: Open the main scene

1. In the Project window, open **Assets/Scenes/SampleScene.unity**.
2. Press **Play**.

The terrain, vegetation and water should now render correctly. If something is still
pink or missing, see Troubleshooting below.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| Pink / magenta materials | A pack is missing or failed to import. Check that all 7 folders exist, then right-click the folder and choose **Reimport**. |
| "Missing Prefab" or missing terrain in the scene | The pack was imported into a different folder, or one is missing. Delete that folder and import the pack again with default paths. |
| Images or models are tiny text files / won't load | Git LFS wasn't installed before cloning. Run `git lfs install` and then `git lfs pull` inside the project folder. |
| Unity asks to upgrade the project | You opened it with the wrong Unity version. Close it and use **6000.6.11f1**. |
| Errors after importing a pack | Try **Assets > Reimport All**. If errors remain, tell the team which pack caused them. |

## Working on the project (committing)

- The asset-pack folders are listed in `.gitignore`, so Git won't pick them up.
  **Don't remove those lines.**
- If you add **another** Asset Store pack, don't commit it. Add its folder to
  `.gitignore` and add its link to `REQUIREMENTS.txt` instead.
- If you **edit a file inside a pack** (for example a material), that change won't be
  shared with the team. Copy the file into our own folder (for example
  `Assets/Materials/`), edit the copy, and use the copy.
- Large binary files (textures, models, audio, terrain data) are automatically stored
  with Git LFS based on the rules in `.gitattributes`.

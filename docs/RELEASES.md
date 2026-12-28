# Making a game release (for players and the launcher)

A **release** is a frozen, numbered copy of the game that people can download, like "Beta 1.0".
You can keep merging pull requests into `master` every day: players and the launcher only ever see
releases, so nothing changes for them until you make a new one.

## Make a release (the easy way, no typing commands)

1. On GitHub, open the repository and click the **Actions** tab.
2. On the left, click **Windows Godot release**.
3. Click the **Run workflow** button (right side). Leave the branch on `master`.
4. Type the version, for example `v1.0.0-beta`, and press the green **Run workflow** button.
5. Wait about 10 minutes. GitHub builds the game on a Windows computer and **test-starts it** first;
   if the game fails to start, nothing is published. A green tick means it worked.
6. Click **Releases** on the repository's main page. Your new release is there.

Leave the version box empty to only build and test, without publishing (the zip is then kept for 7 days
under the run's **Artifacts**). Each version name can only be used once: next time use a bigger number,
for example `v1.0.1-beta` or `v1.1.0-beta`, and later `v1.0.0` for the full game.

### What the version numbers mean

`v1.2.3`: the **1** is a big version, the **2** goes up when you add features, the **3** goes up for
bug fixes. Anything after a `-` (like `-beta`) means "not finished yet", and GitHub marks that release
as a **pre-release**.

## What a release contains

`AdventureRogueLikeForm.zip`: the game. Unzip it anywhere and run `AdventureRogueLike.exe`. Keep the
`.pck` file and the `data_...` folder next to the .exe. The file name is the same in every release.

## For the launcher

* Releases list: `https://api.github.com/repos/AliformD/AdventureRogueLikeForm/releases` (newest first).
  `releases/latest` skips pre-releases, so for `-beta` versions read the list instead.
* `tag_name` is the version, and `assets` lists the files with their download links.
* **Private repository:** GitHub only answers a launcher that is logged in, with a GitHub token
  (read access to this repository). Making the repository public removes that need.

## Other way: a tag from the command line

`git tag v1.0.0-beta` then `git push origin v1.0.0-beta` does the same as typing the version.

## How it works (if you are curious)

`.github/workflows/windows-release.yml` tells GitHub's computers what to do: download Godot 4.8 (.NET),
check the download is genuine, build the game with `tools/windows-release.ps1`, start it once as a test,
zip it, and attach it to a new release. It never runs on normal pushes or pull requests.

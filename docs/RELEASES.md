# Making a game release (for players and the launcher)

A **release** is a frozen, numbered copy of the game that people can download, like "Beta 1.0".
You can keep merging pull requests into `master` every day: players and the launcher only ever see
the **latest release**, so nothing changes for them until you make a new one.

## Make a release (the easy way, no typing commands)

1. On GitHub, open the repository and click the **Actions** tab.
2. On the left, click **Make a game release**.
3. Click the **Run workflow** button (right side). Leave the branch on `master`.
4. Type the version, for example `v1.0.0-beta`, and press the green **Run workflow** button.
5. Wait about 5 to 10 minutes (the first time is slower, it downloads Godot). A green tick means it worked.
6. Click **Releases** on the repository's main page. Your new release is there with two files.

Each version name can only be used once. Next time use a bigger number, for example `v1.0.1-beta`
or `v1.1.0-beta`, and later `v1.0.0` for the full game.

### What the version numbers mean

`v1.2.3`: the **1** is a big version, the **2** goes up when you add features, the **3** goes up for
bug fixes. `-beta` on the end just means "not finished yet".

## What a release contains

| File | What it is |
|---|---|
| `AdventureRogueLike-Windows.zip` | The game. Unzip it anywhere and run `AdventureRogueLike.exe`. Keep the `.pck` file and the `data_...` folder next to the .exe. |
| `release-info.json` | A tiny text file for the launcher: the version, the zip name and which .exe to start. |

These two file names never change from one release to the next, so a launcher can always find them.
Inside the zip there is also `version.txt` with the version, so the launcher can check what is installed.

## For the launcher

* Ask GitHub for the newest release: `https://api.github.com/repos/AliformD/AdventureRogueLikeForm/releases/latest`
  (it skips releases marked "pre-release", so the workflow does not mark them).
* In the answer, `tag_name` is the version, and `assets` lists the files with their download links.
* Download `AdventureRogueLike-Windows.zip`, unzip it, and start `AdventureRogueLike.exe`.
* To check for updates: compare the installed `version.txt` with `tag_name`.

**Private repository:** while this repository is private, GitHub only answers someone who is logged in.
The launcher then needs a GitHub token (a kind of password, made in GitHub > Settings > Developer settings >
Personal access tokens, with read access to this repository). Making the repository public removes that need.

## Other way: a tag from the command line

`git tag v1.0.0-beta` then `git push origin v1.0.0-beta` starts the same build.

## How it works (if you are curious)

The file `.github/workflows/release.yml` tells GitHub's computers what to do: download Godot 4.8 (.NET),
build the game with `tools/export_godot_windows.sh`, zip it, and attach it to a new release.
It only runs when you ask for a release, never on normal pushes or pull requests.

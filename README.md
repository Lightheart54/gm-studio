# Campaign Loom

A local web app for running a tabletop campaign. It keeps track of your story threads, and of which facts your players have actually seen. It helps you prepare a session, run it at the table and debrief afterwards. An AI can help at each step if you want one, but only you decide what becomes canon.

It runs on your own Windows PC or Mac. There is also [an online version](https://campaignloom.net/app/) with the same screens, but without the AI and the handouts so far. It keeps campaigns in the browser, and can sync them with GitHub. Each campaign is a folder of plain text files with its own Git repository. Connect your GitHub account, and the app can keep a private copy of each campaign there too. How it works, and why, is in [DESIGN.md](DESIGN.md).

## Install it

This is an early test, so expect rough edges. Get the newest version from [campaignloom.net](https://campaignloom.net) or the [releases](https://github.com/Lightheart54/campaign-loom/releases), which also say what is new. You don't need .NET or Git for it.

### On Windows

It needs 64-bit Windows 10 or 11, and no administrator rights.

1. Download **CampaignLoom-win-x64-Setup.exe**. It isn't signed yet, so Windows may block it.
2. Right-click the file and choose **Properties**. At the bottom of the **General** tab, tick **Unblock**, then choose **OK**. If there is no **Unblock**, go on.
3. Open it. If Windows still warns you, choose **More info**, then **Run anyway**.
4. Campaign Loom opens in your browser. After that, start it from its icon on the desktop or in the Start menu.

**If Smart App Control blocks it**, there is no way to allow just this app. You would have to turn Smart App Control off for the whole PC, which makes it less protected. [Read more first](https://campaignloom.net/download.html#smart-app-control).

Closing the browser tab leaves it running. To stop it, choose **Quit Campaign Loom** on the first page.

### On a Mac

It needs macOS 14 or later. There is one installer for Macs with Apple's own chip, and one for Macs with an Intel processor. **Apple menu > About This Mac** says **Chip** or **Processor**.

1. Download **CampaignLoom-osx-arm64-Setup.pkg** for an Apple chip, or **CampaignLoom-osx-x64-Setup.pkg** for Intel. The one for Apple chips has a release of its own, which can come a little later.
2. Open it. It isn't signed yet, so macOS says it can't check it. Choose **Done**, not **Move to Trash**.
3. Open **System Settings > Privacy & Security** and scroll down to **Security**. Choose **Open Anyway** beside the installer's name, and confirm with your password. The button is there for about an hour after step 2.
4. Go through the installer. Campaign Loom then opens in your browser. After that, start it from **Applications**.

It has no icon in the Dock while it runs, because its window is your browser. To stop it, choose **Quit Campaign Loom** on the first page. To remove it, quit it and drag it from Applications to the Trash. Your campaigns stay in the **Campaign Loom** folder in your home folder.

### Update it

If the first page has an **Updates** link, Campaign Loom can update itself. It tells you there when a new version is out. Choose **See what's new**, download it, and then choose **Restart and update**. Nothing is downloaded or installed until you say so, and you can turn off looking for new versions on the same page.

Version 0.2.2 and older don't have that link. For those, quit Campaign Loom on its first page, then install the new version over the old one.

**To get previews on Windows**, turn on **Offer previews too** on the same page. A preview is made each time the app changes, so it can be broken or unfinished. You can also install one from the bottom of [the download page](https://campaignloom.net/download.html#preview).

Either way, your campaigns and settings stay. If you use a campaign on more than one computer, update all of them.

## Use only what you need

Choose **Choose features** on the first page. The choice is for every campaign on that computer. Turning something off only hides it, and nothing is deleted.

- **Brainstorming:** see [Brainstorm](#brainstorm).
- **GitHub:** see [Connect GitHub](#connect-github). Without it, everything is still saved on your computer, with its history.
- **Sessions:** planning a session, running it at the table and the debrief.

- **Claude, Local AI and OpenRouter:** see [Choose an AI, or none](#choose-an-ai-or-none).

## Choose an AI, or none

The app works without AI. If you want one, choose **Set up AI** on the first page, turn on any of these and open its settings. Later, that button is called **AI settings**, and the switch beside it turns all AI off or on:

- **Claude** uses your own Claude account through Anthropic's Claude Code. It is on from the start, but does nothing until you set it up. It needs a paid Claude plan or an Anthropic Console account.
- **Local AI** uses the models you have in [Ollama](https://ollama.com) or [LM Studio](https://lmstudio.ai) on the same computer. Nothing you ask leaves it. In LM Studio, its server has to be on.
- **OpenRouter** uses models from many companies through your own [OpenRouter](https://openrouter.ai) account, which you pay for what you use. What you ask goes to OpenRouter and the company that runs the model.

Local AI and OpenRouter are still being tried out, so they are off until you turn them on.

You can set up several. In the settings of each, add the models you want to choose from. To choose one, press the button with the name of the model where you write your question: in a chat, a brainstorm or at the table. The choice is for the whole app. In a chat or a brainstorm you can ask another model while one is still answering. If that model can't answer, the app says why, and your question isn't sent to another one.

## Run it from the source code

This is for changing the app, or for trying what isn't released yet. The steps are for Windows.

### 1. Install what it needs

Open PowerShell and run these one at a time:

```powershell
winget install -e --id Git.Git
```

```powershell
winget install -e --id Microsoft.DotNet.SDK.10
```

```powershell
winget install -e --id Anthropic.ClaudeCode
```

Then close PowerShell and open it again, so it finds the new programs.

### 2. Tell Git who you are (optional)

Git puts a name and email on every snapshot of a campaign. **Anyone who can see a campaign's repository can see both.**

You can skip this step. The app then uses your GitHub name and the private address GitHub gives you if you [connect GitHub](#connect-github), and "Campaign Loom" if you don't. To use a name of your own, set it here. To keep your own email out of it, use that private address, which is under **Settings > Emails** on GitHub.

```powershell
git config --global user.name "YOUR-GITHUB-NAME"
```

```powershell
git config --global user.email "YOUR-GITHUB-EMAIL"
```

### 3. Sign in to Claude Code (optional)

The chat in the app uses Claude Code and its sign-in. You need a paid Claude plan or an Anthropic Console account. Everything except the chat and Claude's suggestions works without this.

```powershell
claude auth login
```

The app can also do this for you, and install Claude Code: choose **Set up AI** on the first page, then **Set up** beside Claude.

### 4. Get Campaign Loom

Run this in the folder where you want Campaign Loom to live:

```powershell
git clone https://github.com/Lightheart54/campaign-loom.git
```

```powershell
cd campaign-loom
```

### 5. Start it

From the `campaign-loom` folder:

```powershell
dotnet run --project app
```

The first start takes a little longer. When it says `Now listening on`, open http://localhost:5210. Press Ctrl+C in PowerShell to stop it.

## Connect GitHub

This is optional. Without it, your campaigns are only on this PC. You need a free [GitHub account](https://github.com/signup).

1. On the first page, choose **Connect GitHub**. The app shows a code.
2. Choose **Open GitHub** and enter the code there. GitHub asks you to allow [campaign-loom](https://github.com/apps/campaign-loom), which is this app. Only enter a code that Campaign Loom is showing you right now.
3. The first time, the app also asks you to choose which repositories it may use. It can always use the ones it makes, so you don't have to add any others.

You do this once on each PC. The app renews the sign-in by itself, and asks you to connect again if you haven't used it for about six months.

- **What it can do:** make private repositories in your account, and read and change the files in those and in any others you chose. It never deletes a repository.
- **To disconnect this PC:** choose **Disconnect** on the first page. Your campaigns stay on this PC and on GitHub.
- **To take its access away completely:** use [your GitHub settings](https://github.com/settings/installations).

## Make a campaign

On the first page, choose **New campaign** and give it a name. Or choose **Try the example** for a copy of [*The Empty Ferry*](https://github.com/Lightheart54/campaign-loom-example), a small made-up campaign with two sessions played and a third ready to run. Its README lists what to look at. The copy is yours, so change anything you like.

Campaigns are kept in a **Campaign Loom** folder in your user folder. The first page shows where, and **Change** moves them to another folder. It copies and checks everything first, and leaves the old copies for you to delete. A new campaign is a folder in there. If GitHub is connected, leave **Keep a private copy on GitHub** ticked to put it there too.

For a campaign that is only on this PC, open **On this PC** in the top bar and choose **Put this on GitHub**.

## Import a campaign from GitHub

On the first page, choose **Import from GitHub**. It lists every repository that Campaign Loom may use and that has a `campaign.md`. Choose **Import** to put a copy on this PC, with its whole history. It then syncs with the same repository. Chats aren't on GitHub, so they don't come with it.

If a campaign isn't listed, follow the link at the bottom of that page to let Campaign Loom use its repository, then look again.

## Save a copy without GitHub

Open the campaign's Sync page from the top bar and choose **Save a copy**. If GitHub is turned off, the top bar opens the save history instead, and the button is there. You get one file with everything in it: pages, pictures, chats and save history. Edge and Chrome ask where to put it, and other browsers use your Downloads folder. Keep it on another drive to be safe if something happens to your PC. It has your secrets in it, so think before you share it.

To get it back, choose **Open a copy** on the first page. It becomes a campaign of its own and never replaces one you already have.

## Delete a campaign from this PC

On the first page, choose the bin next to the campaign. This deletes the copy on this PC and never changes anything on GitHub. The app first checks that GitHub has everything, which it can't do while GitHub is turned off. If something would be lost, it says what, and you have to type the campaign's name to delete it anyway. The campaign's chats and backups are only on this PC, so they are always deleted.

## Sync

The top bar shows whether there's anything to sync. Open it to see what has changed. Choose a change to compare it with the version before, and undo it if you don't want it. Then choose **Sync**. That saves a snapshot, brings in what's new on GitHub and sends your changes there. Chats stay on your PC.

**Save history**, on the same page, lists every snapshot and shows what changed in each one. You can go back to an earlier version of one page or entry there. That is a new save too, so you can go forward again.

## Try things without changing anything

```powershell
dotnet run --project app --launch-profile example
```

This opens a throwaway copy of the example at http://localhost:5211. Each start is a fresh copy. It needs the example in `library/campaign-loom-example`:

```powershell
git clone https://github.com/Lightheart54/campaign-loom-example.git library/campaign-loom-example
```

## Add a campaign with Git

You only need this for a campaign that you don't want to import with **Connect GitHub**. Clone its repository into your campaigns folder, in a folder of its own:

```powershell
git clone https://github.com/YOUR-GITHUB-NAME/YOUR-CAMPAIGN.git "$HOME\Campaign Loom\YOUR-CAMPAIGN"
```

The first page shows where your campaigns folder is, if you have changed it.

A campaign you clone this way syncs with Git's own sign-in on this PC, not with **Connect GitHub**. Git for Windows asks you to sign in the first time.

## Brainstorm

Choose **New Brainstorm** in the top bar, or **+ Brainstorm from here** beside a page. Write whatever comes up, without deciding where it goes. **Add as a note** keeps it, and **✦ Ask Claude** keeps it and gets an answer in the same place. You don't need Claude to use it.

- Select any words, yours or Claude's, to make them an idea, prep, working canon or canon on a page you choose.
- The list on the right shows what Claude can see. Pages join when you name them, and you can take them out.
- Brainstorms are saved with the campaign, including Claude's answers, and are synced with it.
- **Organize this** puts it all in its place: see below.
- When you're done with one, choose **Archive**. It leaves the left column, and **Show archived** there finds it again.
- To keep a chat, choose **Make this chat a brainstorm** below it.

### Organize it

Choose **Organize this** on a brainstorm, or in the menu of a journal entry. What was said is on the left, and the list of things to place is on the right.

- **By hand:** select words on the left and choose **Put the selected text on the list**. The pages they name are filled in for you.
- **✦ Ask Claude** goes through all of it and fills the list, with new pages where they're needed. It points out what clashes with something you have, and leaves alone what you haven't decided.
- For each thing, change the words, pages or status, then choose **Accept** or **Skip**. Nothing is saved in your campaign until you accept it.
- If you already have something close, choose whether it's the same thing, replace it, or keep both.

### Change your mind

Open any idea, prep or working canon. **Replace it** writes something new in its place. The old one is dropped but kept, and whatever was built on it is marked to check. **Copy it to try another version** leaves the original as it is, and you can swap them later. What happened in play only changes in a debrief.

## Tables, items and stat blocks

An entry can be Markdown, HTML, plain text or a mix. A table looks like this:

```markdown
| d4 | Find |
|:-:|:--|
| 1 | A rope |
| 2 | Muddy boots |
```

For a stat block, put Markdown between these two lines, with an empty line after the first and before the last:

```markdown
<div class="stat-block">

### Marsh Hound
**Armor Class** 13

</div>
```

To give it a name and list it under **Stat blocks**, open the entry's menu and choose **Make it a stat block, table, map…**. That works for tables, maps, handouts and rules too. Each one shows on the pages you choose, and can be opened when you run a session.

Use `item-card` instead for an item, or `read-aloud` for text to read out. Scripts, page styles and pictures from the internet are left out, so it is safe to open a campaign someone shared with you.

## Update the source code

This is for a copy you [run from the source code](#run-it-from-the-source-code). Stop the app, then run these from the `campaign-loom` folder and start it again:

```powershell
git pull
```

```powershell
winget upgrade -e --id Anthropic.ClaudeCode
```

## Build the Windows installer

This makes one file that installs Campaign Loom on a PC without .NET or Git. The chat needs Claude Code, which the app helps to install.

```powershell
powershell -ExecutionPolicy Bypass -File installer/build.ps1
```

The installer is `installer/output/CampaignLoom-win-x64-Setup.exe`. It isn't signed, so Windows warns about it: choose **More info**, then **Run anyway**.

An installed Campaign Loom uses the same campaigns folder, colors and GitHub sign-in as one you start with `dotnet run`. Only one of them runs at a time. To stop the installed one, choose **Quit Campaign Loom** on the first page.

## Build the Mac installers

GitHub builds them for a release, so you don't need a Mac. To get them without a release, see "Rehearse a release" below.

On a Mac with .NET 10, this makes the one for Apple chips. Use `x64` for Intel:

```bash
installer/build-mac.sh arm64
```

## Make a release

1. Raise `Version` in `app/CampaignLoom.csproj`, say what is new in `installer/notes/`, in a file named after the version, such as `0.2.2.md`, and merge that.
2. Open [Release](https://github.com/Lightheart54/campaign-loom/actions/workflows/release.yml) on GitHub, choose **Run workflow** and then the green button, with the branch `main`.

GitHub then runs the tests, builds the installers for Windows and Intel Macs, and installs and tries each one. If all of that works, it releases the example campaign with the same version, publishes the app as the latest release with your notes, and updates the landing page. If a test or a build fails, nothing is published, and you can run it again. It also stops if that version is already released or its notes are missing.

**Once, so it can release the example:** [make an access token](https://github.com/settings/personal-access-tokens/new?name=Campaign+Loom+releases&description=Lets+the+release+action+release+the+example&target_name=Lightheart54&expires_in=365&contents=write) for only the repository `campaign-loom-example`, with **Contents** as **Read and write**. Copy it into a [new secret](https://github.com/Lightheart54/campaign-loom/settings/secrets/actions/new) named `EXAMPLE_TOKEN`. When it ends, the action stops at the start and says so.

### Fix a released version

`main` can already hold unfinished work for the next version, such as 0.4. A fix for 0.3 then comes from a branch of its own, `release/0.3`:

1. Fix it on `main` first, so the next version has the fix too.
2. In a pull request to `release/0.3`, add the same fix with `git cherry-pick -x`, raise `Version` to the next one, such as `0.3.1`, and say what is new in `installer/notes/0.3.1.md`.
3. Merge that, and run [Release](https://github.com/Lightheart54/campaign-loom/actions/workflows/release.yml) with the branch `release/0.3`.

The fix is released with the example campaign that 0.3 had. If the workflow files on `main` have changed since, the action stops at the start and says how to bring them over. There are no previews of fixes.

### Previews

You don't have to do anything for these. When a merge changes the app and its tests pass, [Preview](https://github.com/Lightheart54/campaign-loom/actions/workflows/preview.yml) builds and tries a Windows installer, and publishes it with a version such as `0.2.3-preview.4`. Only those who turned previews on are offered it. To make one anyway, choose **Run workflow** there.

### The installer for Apple chips

GitHub often has no free Mac with an Apple chip, so a release doesn't wait for that installer. Once the release is out, [Apple chip installer](https://github.com/Lightheart54/campaign-loom/actions/workflows/apple-chip.yml) starts by itself. It builds and tries the installer, publishes it in a small release of its own, such as `v0.2.2-apple-chip`, and only then offers it in the notes and on the landing page. Until then both say that it isn't ready yet.

GitHub gives up on a job after 15 minutes or more without a free Mac, and the action then asks once more. The whole run is then marked as failed, even if the second try works. If the job "Publish it" passed, all is well. **If the job "No Mac was free" fails**, open the page of the action later and choose **Run workflow**, with the tag of the release, such as `v0.3.0`, instead of the branch `main`. That makes the installer for that release. **If "Build and try it" fails**, something is wrong with the installer, so look at what failed first.

### Rehearse a release

Pull requests run the tests, but build no installers. After a change to the installers or to how the app starts, choose **Run workflow** on [Release](https://github.com/Lightheart54/campaign-loom/actions/workflows/release.yml) with your branch, and tick **Only try it**. It builds and tries every installer, updates each installed app from inside it, and publishes nothing. The page of the run shows the notes, and has the installers under **Artifacts**.

## Change the landing page

[campaignloom.net](https://campaignloom.net) is the `site/` folder. Open `site/index.html` in a browser to see it. Merging a change to `main` publishes it, unless a download link doesn't work. The installers and the version are in `site/download.html`, and are filled in from the newest release. The pages are kept out of search engines during the early test: remove their `robots` lines for the public release.

## Run the tests

```powershell
dotnet test tests
```

GitHub also runs them for every pull request: all of them on Linux, and on Windows and Mac only the ones that could turn out differently there. To run those yourself, add `--filter AlsoOn=Windows` or `--filter AlsoOn=Mac`. If you change something that depends on the system, run all of them on it.

A few use the example campaign, and are skipped when it isn't in `library/campaign-loom-example`.

## Safety

- The app has no sign-in. It answers only to this PC, so don't open its port to your network or the internet: a campaign holds GM secrets.
- The chat runs the Claude Code on your PC with your own sign-in, and uses your own plan or API credit. It is given no tools, so it can't run commands or read and change files.
- The GitHub sign-in is kept encrypted in your Windows account, outside the app's folder and your campaigns. On a Mac, the key to it is in a file that only your account can read. It is sent only to GitHub, and Claude never sees it.
- Only run a copy of this app from someone you trust. A changed copy can do anything your account on this PC can.
- Found a security problem? Use **Security > Report a vulnerability** on GitHub instead of an issue, so it can be fixed before others see it.

## Report a bug or an idea

Choose **Send feedback** on the first page or in the guide. It opens a new issue on GitHub with your text filled in, and you create it there with your own GitHub account. Anyone can read it, so leave out your campaign's secrets.

## If something doesn't work

| What you see | What to do |
|:--|:--|
| Claude Code wasn't found, or is signed out | Choose **Claude settings** beside the message. It installs Claude Code, signs you in, or lets you say where it is. |
| The GitHub sign-in has ended | Choose **Connect GitHub** on the first page again. |
| GitHub didn't accept the sign-in that Git has | This is a campaign you cloned yourself, which uses Git's own sign-in. Choose **Use that account** on its Sync page to use the GitHub account connected in the app. |
| The address is already in use | Campaign Loom is already running in another window, or from its icon. Open http://localhost:5210 to see it. |
| A campaign you added isn't in the list | Check that it is in your campaigns folder, which the first page shows, with its `campaign.md` directly inside its own folder. |
| It was saved by a newer version of Campaign Loom | Update the app on this PC. Until then the campaign can't be opened, so nothing in it is changed or lost. |

## License

Copyright (C) 2026 Cullen Sarles. Campaign Loom is free software under the [GNU Affero General Public License, version 3](LICENSE). You can use, change and share it. If you share a changed version, or let others use one over a network, you have to offer them its source under the same license. It comes with no warranty. Your campaigns are yours, and the license doesn't cover them.

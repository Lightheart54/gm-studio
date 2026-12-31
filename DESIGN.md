# Campaign Loom: design draft

Status: all six steps are built. Threads and sessions share one screen, the workspace, and a session is run from At the table. Both follow the mockups in `docs/mockups/`. Campaigns are made, imported from GitHub, synced, copied to a file and deleted from this PC in the app. Table feedback and explained secrets are planned, not built: see "Draft: journals and working canon". Checked against parts of six chats from two real
campaigns. No real campaign's content belongs in this repository, so the names and examples here are made up.

`docs/architecture.svg` shows how the parts fit together, and which exist and which are planned.

## The problem

Prep that never gets said at the table isn't true yet. Long chats lose that distinction: an idea
from three weeks ago reads the same as something the players witnessed. Campaign Loom records how
settled each piece of information is, and uses that to decide what Claude gets told.

## Certainty

Every fact has one state. These are named states rather than a percentage, because each one
changes what the tool does with the fact.

| State | Meaning | What Claude is told |
|:--|:--|:--|
| `idea` | A possibility. May contradict other ideas. | Left out unless asked for |
| `prepped` | The current working truth. Free to change. | Included, labelled as changeable |
| `working` | True in the world and shaping play, but the players haven't seen it. Can still change. | Included as true, with a check that a change still fits |
| `canon` | Established in play. Records the session. | Included as fact |
| `canon`, marked early | The GM is sure of it, but it hasn't come up in play. Has `early: true` and shows a flag. | Included, and told never to say it happened |
| `retired` | Dropped or replaced. Kept for history. | Left out |

Rules:

1. Only the GM makes something canon. The debrief is where play is recorded, and it clears the early flag. Canon marked
   before play stays flagged and can be changed. Nothing Claude proposes becomes canon by itself.
2. Changing canon that play established is a retcon: the old fact is retired and linked to its replacement.
   Rules 1 and 2 are kept by the code that saves, not only by the screens: `CampaignStore.Save` refuses to make something canon that happened in play, or to take that back, unless a debrief decided it.
3. Being said is different from being true. If an NPC lies, it is canon that they said it. Whether
   it is true is a separate fact with its own state.
4. `known_by` records who knows a fact: only the GM, chosen characters, or all the players. A secret can be prepped, or canon and still
   unknown to the party. See "Who knows it".

### Who knows it

Asked for by the GM on 2026-12-27: any idea, prep or canon can be known to the GM only, to some characters, or to all the players.

- In the file, `known_by` is empty for the GM only, `party` for all the players, or a list of pages such as `threads/bran`. A name
  or an alias written by hand works too, and one with no page is kept. Files from before this need no change.
- It is separate from how certain a fact is, so changing one never changes the other. It can be changed in any direction at any
  time, also for what play established.
- The GM picks from the player characters in play. Any other character already in the file is listed too.
- What only some characters know is still a secret: At the table lists it under Secrets, with who knows it.
- Claude is told who knows each fact, and that a recap or anything else for the players uses only what all the players know. The
  player recap, when it is built, must use `Knowledge.IsPublic` in `Campaigns/Knowledge.cs`.
- In a debrief, something that happened becomes known to all the players, unless the GM ticks that they don't know. The
  characters who already knew it still do.

## What the real campaigns added

| Seen in the chats | Change to the model |
|:--|:--|
| Claude guessed who a character's grandmother was; the next chat planned a fight around it | `source: gm / claude / table`. Anything Claude invents starts as `idea` until the GM accepts it |
| The cause of something in the world changed, which reframed three things built on it | `depends_on`. Changing a fact flags everything built on it for review |
| Something the GM hadn't decided: "even you don't know yet" | Open questions. Claude is told not to settle them. Kept as plain lines in the session's direction and carried to the next session until the GM removes them |
| An item has three versions, depending on how a fight ends | Branches: prep tied to an outcome. Reconcile keeps one and retires the rest |
| A stat block went unused, then was picked up again for the next fight | Unused prep returns to a shelf instead of being lost |
| The same name spelled two ways | `aliases` on every named entity |
| In a chat titled for one session's prep, Claude says it is on the next one's | Sessions have their own id and date; chat titles are never trusted |

`known_by` held up as designed: who had hired the party was still a GM secret after several sessions,
and the player recap had to leave it out. So there are two exports: a GM brief and a player recap.

## Files

```
library/<campaign>/     its own private Git repository
  campaign.md
  topics.md             the folders in the left column
  sessions/   threads/   brainstorms/   entries/   images/
```

`library/` stands for the campaigns folder, wherever it is: see "Where things are kept". Each campaign in it is its own
repository, so nothing from a real campaign ends up in the app's.

Player characters, NPCs, places (`location`) and items (`loot`) are threads with a
different `type`, in the same folder. So is `taste`, what the table enjoys. Factions can become a type the same way.
Stat blocks, tables, maps, handouts and rules are entries: see "Kinds of entry". Places and items aren't offered as threads for a session, and taste is only given to Claude if the GM adds it to a chat.

Each file is markdown with YAML front matter. A fact is an entry with a state, and each entry is its own file, so
one NPC can have a mix of canon and tentative facts. `on` lists the pages that show it: see "Entries on several pages".
The body of a thread is free-form notes, never treated as canon. The examples are sample text.

```markdown
---
type: thread           # thread (a story) | pc | npc. A file without a type is a story
title: Who really rules Winter Vale?
status: open            # open | dormant | resolved | dropped
last_touched: s15
links: [threads/caldrithane]
---
Loose notes go here.
```

`entries/2026-12-25-the-imprisoned-lord.md`:

```markdown
---
type: entry
on: [threads/winter-vale]
written: 2026-12-25T18:40:00
state: prepped
source: gm
replaces: entries/2026-12-24-only-a-representative
depends_on: [entries/2026-12-25-the-lord-is-held]
---
The imprisoned Lord is Caldrithane.
```

An entry can also have `session` and `known_by`. Saving writes only the entries that changed. A thread that still
has facts in its front matter is reported as a file that couldn't be read, and is left alone. An entry whose
thread is missing is reported too.

Any thread can also have `aliases` and a `summary`. A player character has a `player`, and an NPC has a
`role`. The summary is the GM's own description, passed to Claude as a description and not as canon.
Links work both ways, whichever file holds them. Any thread can have a `color`, such as `'#62a8ff'`: see "Colors".

### Entries on several pages

Asked for by the GM in issue 5, and built on 2026-12-27. An entry shows in full on every page it is about, and is changed in one place.

- The first page in `on` is the entry's home. It is saved with that page, and taking it off its home makes the next thread its home. The last page can't be
  taken away. The code is `Campaigns/EntryPages.cs`: use `EntryPages.On` for what a page shows, and `page.Entries` only for what is saved with it.
- The format didn't change, because `on` was always a list. A page in it that doesn't exist is ignored and stays in the file, unless it is the first.
- The GM picks the pages under **Shows on**. Pages that its words link to or name are offered first, by comparing names, without Claude.
- An idea, prep or canon needs a thread as its home. A note from a session's journal can show on threads too. A session shows only what was written there, even if
  an entry lists it. Notes on what the table enjoys stay on their own.
- An entry on two pages connects them, and Connected threads shows it as the reason. Its links count on each of its pages.
- Claude is told it once, with all its pages. A session that uses any of its pages has it, and a debrief marks all of them as touched.

### Kinds of entry

Built on 2026-12-27, as step 2 of "Draft: brainstorm first, organize after". A stat block belongs to the thread it came up in, and the Stat blocks area is only a list.

```markdown
---
type: entry
on: [threads/greywater]
kind: stat-block        # stat-block | table | map | handout | rules
title: Reedback
was: threads/reedback   # only if it was a page before format 2
---
**AC** 13 **HP** 52
```

- An entry with a kind has a name (`title`, and optional `aliases` and `color`), so it can be linked, found, put in a folder and used in a scene like a page. In the code `Entry`
  is an `IPage` too, but `Campaign.Pages` doesn't list it: use `Campaign.Find` for a key that can be either.
- It can have a status like any entry, or none. None says only that the GM has it, and Claude is told that under "AT HAND", apart from the journal.
- It can wait without a page, and then opens in the list of its kind. Any other entry needs a page. `Campaign.Unplaced` holds the ones that wait.
- Any entry can be made one of these from its menu, by hand. At the table has them under Locations, Creatures, Loot and Rules, and they aren't listed as secrets.
- Places and items stay pages, because they have a history of their own.

**The update to format 2** (`Campaigns/KindsOfEntry.cs`) makes the old pages of these types into entries:

- One goes on the pages it was linked with by hand, in either file. Without those, it goes on the pages whose text links to it or that it links to. Otherwise it waits without a page.
  It gets no status, because the app can't know if it was used.
- `was` keeps its old address, and `Campaign.Find` and links go by it. So no other file is changed, which keeps the first sync afterwards small.
- A page with entries of its own stays a page, and so does one that a debrief or plan has something for. It is listed in its area, where the GM can make it an entry once that is moved.
- Two PCs that update on their own write the same files, so they don't conflict. An old PC can still send an entry for a page that became one here: it is shown on the page where that
  one went. A page it sends stays a page until the GM makes it an entry.
- Undoing only a removed page on the Sync page brings the page back beside its entry. Nothing is lost.
- Fields the GM had made up that now have a meaning (`kind`, `title`, `aliases`, `color`, `was` on an entry) become `my_kind` and so on.

### Brainstorms

Built on 2026-12-27, as step 3 of "Draft: brainstorm first, organize after". The GM writes whatever comes up, asks Claude or doesn't, and puts things in their place later.

`brainstorms/2026-12-27-2012.md`:

```markdown
---
type: brainstorm
title: Who cut the rope?
started: 2026-12-27T20:12:05
started_on: threads/the-empty-ferry   # where the GM was. It decides nothing
archived: true                        # only once the GM has put it away
---
```

- **Each part is an entry**, `on` the brainstorm, with `source: gm` or `source: claude`. So everything an entry can do works here too: take some of its words, link,
  draw, make it a stat block, drop it. Two people adding to one brainstorm don't change the same file. Later `source` can hold a person's name.
- Like a session, it holds words only: an idea, prep or canon has to be on a thread (`EntryPages.OnlyWords`). Selected words go to a thread the GM picks, and the one it
  started from is filled in. The idea keeps who said it.
- It reads from top to bottom. A new one has no file until something is written in it, and is named after its first words until the GM names it.
- **Active or archived**, asked for by the GM on 2026-12-27: once everything is in its place, a brainstorm shouldn't be in the way. **Archive** takes it out of the left column
  and the list beside its page, where "Show archived" brings the list back. It can still be found and linked, and nothing in it changes. Adding to it makes it active again.
- Claude's words can't be edited there, because the page shows who said what. The GM can take any of them and change them after that.
- **What Claude can see** is listed beside it, page by page: everything on the page it started from, what is canon, working canon, prep or at hand on the pages the GM
  names, what already came out of the brainstorm, and the names of all other pages. Names are found by comparing words. A page Claude names doesn't join. The GM can take
  a page out or add anything.
- Everything is sent again with each question, so Claude always works from the parts as they are now. No Claude conversation has to be kept, and it goes on on another PC.
  Very long ones lose their beginning, as chats do.
- Session steps and other chats don't see a brainstorm unless the GM adds it.
- **A chat can be made a brainstorm** with one button. It copies the chat, and the chat stays on the PC as it was.
- The update to format 3 changes only the number. It is a new format because an older app would report every part as an entry without its page.
- The code is `Modules/Brainstorming/`. What Claude can see is in its `StormBrief.cs`, and what it is told to do is in `Steps/brainstorm.md`.

### Organize

Built on 2026-12-27, as step 4 of "Draft: brainstorm first, organize after". It opens from a brainstorm or from the menu of a journal entry, and puts what was said beside a list of things
to place. The code is `Organizing.cs` and `OrganizePage.razor` in `Modules/Brainstorming/`. What Claude is told to do is in `Steps/organize.md`.

- **Nothing is in the campaign until the GM accepts it.** The list is in `.studio/organize/`, on this PC only, so leaving the page loses nothing.
- Accepting makes an entry on every page it is about, with `from`, and crosses the words out where they were said. It keeps who said them. A new page is made with the first thing that needs it.
- **By hand**: the GM selects words. The pages they name are filled in by comparing names, and so is something close that the campaign already has, by comparing words. An entry's own page
  is filled in too, but not the page a brainstorm started on.
- **✦ Ask Claude** fills the same list. It gets the parts word for word, everything live on the pages they name with an id for each, and only the names of other pages. A page the GM took out of
  the brainstorm stays out. It quotes the words it means, and the app finds them, also without their formatting. An unknown page or id in its answer is left out.
- What is close or clashes shows beside the new thing. The GM chooses: *it's the same thing* (the words link to it), *replace it*, or *keep both for now*. Only an idea that Claude says clashes
  starts on *replace*. Anything firmer starts on *keep both*, so "Accept all as shown" never drops prep or canon that the GM didn't choose to drop.
- Everything starts as an idea, whatever Claude says. Canon marked here is flagged as not in play yet.
- What the GM hasn't decided is listed apart, and nothing is made of it.
- What was skipped stays where it was said. It can be put back on the list, and Claude is told not to suggest it again.
- A page that got prep or firmer shows its summary, to change by hand or with Claude. An idea never leads to that, so it can't slip in as a description.
- Once the list is empty, it offers to archive the brainstorm.

### Replacing and forking an entry

Built on 2026-12-27. Before that, only a debrief could replace a whole entry. The code is `Campaigns/Versions.cs`.

- **Replace** writes a new entry with `replaces`, as settled as the old one and on the same pages. The old one is dropped and kept, and each shows the other. What was built on it points at the new
  one and is flagged. Session plans follow too. The new one starts as known to the GM only, so nothing is given away.
- A replaced entry can come back only once the one that replaced it is dropped.
- **Fork** makes a copy with `fork_of`, and the original stays live. The copy is an idea, however settled the original is. Claude is told that only one of them can be true.
  "Use this instead of the original" replaces the original with it, and it becomes at least as settled.
- `fork_of` is a new optional field, so the format number didn't change. It isn't `from`, because that means the words were taken over.
- **What play established can't be replaced**, only copied to try out an idea. Something with a kind can be copied but not replaced, because links and scenes use it by name.

### The format number

`campaign.md` says which version of the file format the campaign has, so a later app can tell what it is opening:

```markdown
---
format: 3
---
# Winter Vale
```

- New campaigns get the number. One without it is format 0, because there was no number at first.
- **Every format change comes with an automatic update from the format before it.** That is a rule the GM set on 2026-12-27. Raise `CampaignStore.Format`
  and add the step to `Updates.Steps` in the same change; a test fails if one of them is missing. Someone who skipped versions gets every step in between.
- The update runs by itself when a campaign is read, so it also reaches one that was just imported or copied into the folder. First it copies
  the markdown files to `.studio/backups/format-…`. If a step fails, everything is put back, and the first page says why the campaign can't be opened.
- An update isn't saved as a snapshot by itself. It shows up as changes on the Sync page, like any other.
- A step must be safe to run twice, in case the PC is switched off halfway. The first step that changes more than the number also has to deal with
  two things: files in the old format that a sync brings in later, from a PC that wasn't updated yet, and undoing the update file by file on the Sync page.
- Raise the number only for a change that an older app would misread or damage. A new optional
  field at the top of a file isn't one, because the app keeps fields it doesn't know. A new field deeper in a file is one, because an older app reports that
  file as unreadable.
- A folder without a `campaign.md` is left as it is.
- **An older app leaves a newer campaign alone.** The first page lists it and says to update the app. It can still be deleted from the PC. It isn't
  imported, and a sync doesn't bring in a newer format from GitHub: the snapshot is saved on this PC, and the GM can go on working.
- **The example campaign can move to a new format together with the app.** Each installed version downloads the example that was tagged for it: see "Releases".

### What an entry can hold

Asked for by the GM on 2026-12-27: an entry can be Markdown, HTML, plain text or a mix. That settles tables, items and stat
blocks for now, and is what later customizing builds on.

- It works wherever such text is read: the journal, summaries, notes, facts, scenes, At the table and the chat. Files from before need no
  change. New screens use `Rich.razor`. Labels, titles and search use the words without the formatting: `Links.Said`.
- Tables are written with `|`, and can sit right against the text around them. In HTML, an empty line switches back to Markdown.
- There are three ready-made looks: `stat-block`, `item-card` and `read-aloud`. The file stays readable without the app:

  ```markdown
  <div class="stat-block">

  ### Marsh Hound
  **Armor Class** 13

  | STR | DEX | CON |
  |:-:|:-:|:-:|
  | 14 (+2) | 12 (+1) | 13 (+1) |

  </div>
  ```

- **HTML can come from someone else**, because campaigns are shared. `Campaigns/Markup.cs` has lists of the tags, attributes and
  styles that are allowed, and writes each tag again from them. Nothing the entry says is copied to the page as it is. So there are no scripts
  or forms, no classes of the app's own, and nothing that moves over the rest of the screen. To allow something new, add it to those lists and to `MarkupTests.cs`.
- Nothing is loaded from the internet. A picture from a website is shown as a link to it. The browser is told to refuse too, in `Program.cs`.
- `<style>`, SVG drawings, videos and embedded pages are left out, and the page says so. Styles on a tag are kept if they are on the list.
- A text color is made readable on the theme, or on the background the entry gives it. A background without a text color gets black or white text.
- Something in angle brackets that isn't HTML, such as `<DC 15>`, is only text.
- Promoting works inside all of it. One cell is taken alone. Several cells take their whole rows, with the table's heading. A whole table, or a
  selection across HTML, is taken as a block with every tag closed. All the words of a stat block mean the block itself.
- Inside HTML and around whole blocks, crossed-out text is `<del>…</del>` instead of `~~…~~`. The link to what it became follows it in the same way.
- Claude gets tables and HTML with their lines kept, and may suggest them as ideas.

### Links and notes

Obsidian does this well, and it was considered as a replacement. The decision was to keep this app and
these files, and build the linking here.

- `[[Name]]` and `[[Name|shown text]]` work in notes, summaries and facts. A name is a title, an alias, a
  session's id or a file name, in any case. Titles and aliases win over file names.
- Backlinks are worked out from the files each time, never stored, so they can't go stale. Links in
  retired facts and in code blocks don't count.
- A name that several pages share is never guessed. The GM picks, and can settle it for that page, which
  writes the file into the link: `[[threads/tovin|Gran]]`. A name nothing has offers to create the page.
- Renaming a page lists the links that would break, then updates them or keeps the old name as an alias.
  Canon keeps its wording: `[[New name|Old name]]`.
- Notes are saved on their own, as the GM types, without rewriting the front matter. If the notes in the
  file changed in the meantime, both versions are shown and nothing is overwritten.
- Notes are not facts. Only the chat on that thread's own page gets them, marked as unconfirmed. Session
  steps never do. Claude gets links as plain words.
- A `[[link]]` between two threads joins them for the idea chat, like an entry in `links`.
- Fields the app doesn't know are kept word for word, and the GM can add simple ones. This works for
  threads, sessions and entries.
- A campaign folder holds everything about the campaign and refers to nothing outside it, because it is
  its own repository. In Obsidian, links by title don't resolve, because it goes by file name.

Thread status and fact certainty are separate: an open thread can hold canon facts.
Factions also carry clocks. Each tick records its session and cause, and has a certainty state too,
since an off-screen move the players haven't felt can still be changed.

## The loop

Every session goes through six steps. Each step saves its result to files, and the next one starts
from those files instead of from the chat history. That is what keeps discarded ideas from leaking
forward: a rejected concept from step 3 is simply not in what step 4 reads.

| Step | What happens | Reads | Saves |
|:--|:--|:--|:--|
| 1. Interview | Claude asks the GM where the session should go: tone, goals, must-haves, who needs spotlight | Last debrief, open threads | Direction |
| 2. Threads | Claude suggests threads that fit, and says why: gone quiet, due to pay off, tied to a PC, clock about to fill | Direction, thread board, shelf | Chosen threads |
| 3. Concept | Review and iterate until the GM approves it | Direction, chosen threads, their facts | Approved concept as `prepped`; rejected ideas as `idea` or `retired` |
| 4. Prep screen | Scenes, NPCs, stat blocks, clocks and outcome branches, laid out for the table | Approved concept | Session prep |
| 5. Run | Prep screen beside a live chat that helps with changes | Session prep, canon, open questions | Table log |
| 6. Debrief | Review and codify | Session prep, table log | Canon, updated threads and clocks, player recap |

Steps 1 to 3 save to the session file, and each has its own gate:

- A new session can start once the last one has been debriefed.
- **Interview** saves `direction`. Claude's version waits in `suggested_direction` until the GM uses
  it. Threads and Concept get nothing until the GM confirms the direction, and editing it later
  takes the confirmation away.
- **Threads** saves `picks`, each `suggested`, `picked` or `passed`, with Claude's reason. A reason is
  a suggestion, not a fact. Claude can't reopen one the GM passed on. Concept is told only about
  picked threads.
- **Concept** saves a title, a summary and `pieces`. Each piece is one new thing the session adds, and
  the GM chooses: use it (`prepped`), keep it (`idea`) or drop it (`retired`). Pieces become facts
  only when the whole concept is approved, and none can be left undecided. The GM can change their
  mind and approve again until the debrief has settled the piece.

Step 5 has its own rules. Answers must be short enough to use mid-scene. Something Claude suggests
is not canon because it was suggested; the GM marks what was actually said, with one tap or a quick
note. The log is raw material for the debrief, not canon itself.

Step 6 goes through each prepped item: *happened*, *happened differently*, *not yet* (to the shelf),
or *drop*. Then it covers what was improvised, using the table log. Only this step
records what happened in play.

## Screens

The mockups in `docs/mockups/` are the reference for both screens.

**The app's name and icon**, asked for by the GM on 2026-12-28, are at the top of the first page. The icon is also at the right end of a campaign's
top bar and At the table, where it goes back to the first page, and on the browser tab and the page that says the app has stopped. It keeps its own colors in every theme. `app/wwwroot/icon.svg`
is a copy of `installer/campaign-loom.svg`, and so is `site/icon.svg`, so change all three together.

**The workspace** has four parts. Threads and sessions use the same layout. A brainstorm has no chat beside it, because Claude answers in it. What Claude can see is there instead.

- *Topics*, on the left. The GM makes and names folders, and drags pages into them. A page sits in one folder. Anything
  not in a folder is listed below, by kind. Folders are saved in `topics.md`; which ones are open is not.
  Sessions are always on top, then the active brainstorms. The top bar has **New Brainstorm** on every page. The GM asked for both on 2026-12-27.
- *The sheet*, in the middle: details, summary, then the journal. A session's sheet has its steps above the journal.
  Claude can draft a summary. It never replaces the GM's words until the GM says so. An idea, prep or canon opens where it stands in
  the journal, with its words, status, who knows it and the text it came from. The GM asked for this on 2026-12-27. The mockup
  still shows it under the connected threads. Status and who knows it are saved on each click. Words have a Save button. Something
  dropped stays in its place until it is closed, so a wrong click can be taken back.
- *Connected threads*. *Mentioned* is worked out from links, with the direction and where they are. *Recommended* uses
  plain signs (a name that comes up without a link, a shared session, a shared connection), and Claude can be asked for
  more, with reasons.
- *Chat*, on the right. When the GM asks whether something fits, Claude answers with *fits*, *fits with an explanation* or
  *breaks something*, and reasons. The GM can hide it to a thin strip, asked for on 2026-12-27. It stays hidden on every page
  in that browser until the GM shows it, or starts a chat from an entry. A reply that is on its way still arrives.

Pictures can be pasted, dropped or drawn into an entry. They are saved in the campaign's `images/`. Claude is told that
a picture is there, but doesn't see it. Generating pictures is not built.

**Photos of paper** were asked for by the GM on 2026-12-30: players and the GM photograph a drawing or handwritten notes, and that goes into the campaign.

- It is part of the module Players, so it is off until that is turned on.
- The players' page takes the photo, and the GM's own phone can use it too: see "Players". The photo itself always stays in the entry.
- **Read the words in its picture**, in the menu of an entry, asks the AI to write out what is on it (`Steps/read-picture.md`). This is the only time that an AI sees a picture, and only the one the GM chose.
- What it read goes in the edit box after the entry's own words, with [?] where it isn't sure. Nothing is saved before the GM has looked at it. Then it is text like any other, for Organize or for making it an idea.
- It works with Claude and with OpenRouter models that see pictures. Models on the PC can't do it yet.

**At the table** shows one scene at a time: text to read aloud, what might happen, the secrets in play, who is in it, and
quick notes. Every tap and note goes in the session's `log`. Nothing there is canon. The debrief lists what was logged,
with "Revealed" already answered as happened, and the GM checks it.

Scenes come from the Scenes step (step 4). The GM writes them, or uses Claude's drafts one at a time. Claude can only name
pages and secrets that exist.

Notes from before the journal stay in the file. The page shows them as "Earlier notes" until the GM moves or clears them.

## Colors

Asked for by the GM on 2026-12-27: control over the app's colors, and a color for each character or thread.

- **The theme** is for the whole app, not one campaign. The palette button in the top bar opens it. It is saved in
  `theme.json` with the app's settings, and in no campaign, so it stays on this PC. Only colors that differ from the
  usual ones are in it.
- `Components/Theme.cs` holds the usual colors, which are the mockups', and three ready-made themes: Studio (the usual one),
  Ember and Parchment (light). The GM changes 14 colors, and the softer tints are worked out from them. `app.css` and
  MudBlazor both get their colors from there, so new styles use its variables and never a fixed color.
- **A page's color** is in its own file, so it is synced with the campaign. It is optional, and a file without one isn't
  touched. Characters, threads and resources can have one. Sessions can't. A value that isn't a color is kept but not used. Claude isn't told.
- It shows wherever the app names the page: links in text, cards, the left column, search, the `[[` list, the chat's
  list, scenes, the debrief and At the table. New screens use `Named.razor` for a name, or `ThemeStore.Style` for a card.
  Plain drop-down lists aren't colored.
- **Names nobody linked** are pointed out too, asked for by the GM the same day, so an existing character isn't used by
  accident. This covers chat, entries, notes, facts, summaries, scenes and At the table. They have a dotted line, in the page's
  color if it has one, and links have a solid line. Clicking one opens the page, except at the table. It counts titles, aliases, and a character's first name
  if no other character has it. A name with a capital only counts when it is written with one, so "hope" isn't Hope. Nothing is written to the file, and it isn't
  a link: backlinks and Connected threads don't change. While the GM types an entry, notes or a chat message, the names used are listed by the
  box. The code is `Campaigns/Mentions.cs`, and new screens use `Mentioned.razor` for plain text.
- It never looks like a certainty label. Those are always a pill with a word in it. A page's color is a dot, its name, or
  the top edge of its card.
- **Text stays readable.** A text color, or a page's color, that would be too close to its background is shown lighter or darker,
  to at least 4.5 to 1. The color the GM picked is what is saved. If the backgrounds are so far apart that nothing can
  be read on all of them, the Colors page says so.

## Saving a page

Built on 2026-12-28. Two tabs, a sync, Obsidian or another program can change a file while a page is open.

- **A save never overwrites a newer file.** The app remembers what each file said when it was read. If the file says something else by the time of saving, nothing is
  written, every open page reads the files again, and the GM is told to make the change again.
- A change to several files is checked as a whole first. So a debrief is never saved by halves because one file was newer.
- Only what was changed on the page is written. A newer version of anything else doesn't stand in the way.
- What the GM types or taps during a session is applied to the session as it is in the files at that moment (`Change` in `Modules/Sessions/SessionPage.cs`), so it is hardly ever refused.
- Screens save with `Saver`, which shows a problem at the top of the page, or with `CampaignStore` if they have a better place to say it. Notes keep their own way: see "Links and notes".
- It isn't a lock. Another program that writes in the same instant can still win.

## Saving and syncing

Asked for by the GM on 2026-12-26. The top bar shows how many changes aren't on GitHub yet, and opens the Sync page.

Since 2026-12-28 it is in two parts. **Saving on this PC** is the core and always on: snapshots, looking at changes, undoing them, the history and copies.
The code is `Campaigns/Saves.cs`. **GitHub** is a module that sends those saves somewhere, in `Modules/GitHub/`. While it is off, the top bar counts what isn't in a
snapshot and opens the save history, which then has what is needed to save, undo and make a copy. The core knows the module only as `IElsewhere`. Deleting a campaign
doesn't trust what is on GitHub while the module is off, because it can't ask.

- A *snapshot* is a Git commit of the whole campaign folder on this PC. The GM can save one at any time, and codifying a
  debrief saves one. *Sync* saves a snapshot, brings in what's new on GitHub, then sends what's new here.
- Files changed on only one side are taken in without asking. A file changed on both sides stops the sync before anything
  is sent or brought in. The GM sees both versions and keeps one, or both changes if they are on different lines and the
  result can be read. A choice counts only for the versions that were shown.
- The version that wasn't picked stays in the history. The app never forces a push.
- The merge is worked out beside the files, which change only once it is complete. If a file is edited meanwhile, Git
  refuses, and the sync starts over.
- The app looks at GitHub when a campaign is opened, at most every ten minutes. It sends nothing unless the GM syncs.
- **Looking at changes and undoing them** was asked for by the GM on 2026-12-27. Each file on the Sync page opens to show what changed, with the
  words that differ marked. What's new on GitHub can be looked at too, but not undone.
  - Undoing a change that isn't in a snapshot goes back to the last snapshot. Undoing one that is goes back to the version on GitHub, and
    saves a snapshot of only that file. The history isn't rewritten, so the undone version is still in it, and the next sync sends that history.
  - It works on whole files, and only counts for the versions that were shown. If the file has changed since, nothing is undone.
  - The undone version is kept in `.studio/backups/`. The page can bring it back until the app is restarted, unless the file has changed since.
  - Undoing a new file removes it. The page says what else mentions it. If that would leave another file unreadable, such as an entry
    without its page, nothing is changed and the page says which file to undo first.
- **Save history** was asked for by the GM on 2026-12-27. It is linked from the Sync page and lists every snapshot by day, with its note, what kinds of pages
  changed and whether it is on GitHub yet. Opening one shows its files, and what changed in each. The code is `Campaigns/Saves.History.cs`.
  - What a sync brought in at once is one save in the list, because it changed this campaign at once.
  - The GM can go back to an earlier version of one page, entry, session or picture, decided on 2026-12-27. The whole campaign can't go back, because
    that would also take back canon from later debriefs.
  - Going back makes a new save of only that file, and the history isn't rewritten. Changes to the file that weren't saved yet get a save of their own first, so
    the GM can always go forward again.
  - It only counts for the file as the GM saw it. If it would leave another file unreadable, such as an entry without its page, nothing is changed.
  - If an entry has another status now, such as canon, the page says what it would become.
- `.studio/` (chats and backups) is never saved, whatever the ignore list says. A campaign folder that isn't its own
  repository is refused, so a campaign can't end up in the app's repository.
- It uses the PC's own Git, with Git's saved GitHub sign-in or the app's own: see "Connecting GitHub". The app never asks for a password. The code that runs Git is in
  `Campaigns/Saves.cs`, and what talks to GitHub is in `Modules/GitHub/Sync.cs`.

## Where things are kept

Asked for by the GM on 2026-12-27, so that Campaign Loom can become an installed app: an update replaces the app's folder, so nothing of the GM's can be in it.
The code is `Campaigns/Places.cs` and `Campaigns/MoveLibrary.cs`.

| What | Where |
|:--|:--|
| Campaigns, with their chats and backups | `Campaign Loom` in the GM's user folder, or a folder they choose |
| Colors, the GitHub sign-in, and which campaigns folder to use | `%AppData%\CampaignLoom` |

- It isn't Documents, because OneDrive often syncs that and can damage a Git repository. The app warns about synced and network folders, and refuses its own
  folder, a folder in another Git repository and a whole drive.
- The folder is settled while the app starts, before a campaign is open. When the GM changes it, the app stops its pages, waits for Git, and starts over in the
  same process.
- A move copies every campaign whole, compares each file by checksum, and only then uses the new folder. If anything goes wrong, the old folder stays in use. The old
  copies are never changed or deleted.
- If the folder is gone, such as on an unplugged drive, the first page says so. It never makes an empty one in its place.
- Campaigns that are still in `library` beside the app stay in use there until the GM moves them. For whoever works on the app, `library` stays the place for the example.
- `CampaignsPath` in the settings or on the command line makes the app use one folder, whatever the GM chose.
- The app was called Fractal Stories for a few hours on 2026-12-27. On the first start as Campaign Loom it copies the colors and the choice of campaigns folder from
  `%AppData%\FractalStories`. Campaigns in the `Fractal Stories` folder stay there, in use, until the GM moves them with **Change**.
- The sign-in isn't copied, because it belongs to the GitHub App of the old name. The old files are removed once the GM has connected again.
- Claude Code deletes its conversations after a while. A chat then goes on in a new one, which starts with the messages the app kept.

## Installing and starting

Asked for by the GM on 2026-12-27. A GM gets one file, `CampaignLoom-win-x64-Setup.exe`, and never needs a terminal, .NET or Git. The chat needs Claude Code, which the app helps to install: see "Setting up Claude, or going without".

- **Velopack makes the installer.** It installs for one Windows user without admin rights, and updates the app from inside: see "Updating".
  `installer/build.ps1` builds it, and works on Windows, Linux and Mac. The version is in `app/CampaignLoom.csproj`. `dotnet-tools.json` has Velopack's own tool,
  which has to be the same version as the package.
- **The package name `CampaignLoom` and the channel `win-x64` can't change** once anyone has the app, because an installed copy finds its updates by them.
- There is one installer, for Intel and AMD. Windows 11 on ARM runs it too, by translating it, so a GM doesn't have to know what their PC has. One made for ARM can be added
  as a channel of its own.
- The app goes in `%LocalAppData%\CampaignLoom`, with shortcuts on the desktop and in the Start menu. An update replaces that folder, and uninstalling removes it. The campaigns,
  colors and sign-in are elsewhere and stay: see "Where things are kept".
- The installer isn't signed yet, so Windows warns about it. `--signParams` after the build command signs it, once there is a certificate.

### On a Mac

Asked for by the GM on 2026-12-27, for invited testers with Macs. It is the same app, and a campaign moves between a Mac and a PC through GitHub or a saved copy.

- **There are two installers**, `CampaignLoom-osx-arm64-Setup.pkg` for Apple's chips and `CampaignLoom-osx-x64-Setup.pkg` for Intel. Velopack makes them with `installer/build-mac.sh`.
  The channels `osx-arm64` and `osx-x64`, and `net.campaignloom.app` in `installer/Info.plist`, can't change once anyone has the app.
- **GitHub's Macs build and try them**, because an installer for Macs can only be made on one: see "Releases".
- **It is an installer and not a zip**, because macOS marks what was in a downloaded zip as untrusted, down to each file. What an installer puts in place isn't marked, so a GM allows one thing once.
- The installers aren't signed. macOS blocks them until the GM chooses **Open Anyway** in System Settings. An Apple developer account would take that away: `--signAppIdentity`,
  `--signInstallIdentity` and `--notaryProfile` after the build command.
- **The program that the icon starts hands over to a second process and ends** (`Launch.Detach`). macOS sends a click on the icon of a running app to that app and starts nothing,
  so without this a GM who closed the tab couldn't get it back from the icon. There is no icon in the Dock while the app runs.
- The settings are in `~/Library/Application Support/CampaignLoom`. ASP.NET keeps the key to the GitHub sign-in in `~/.aspnet/DataProtection-Keys`, where only the GM's account can
  read it. That is weaker than on Windows, where the account itself encrypts the key.
- Claude Code's installer and sign-in open in the Terminal, from a small file that deletes itself.
- The app warns about Documents and Desktop as a campaigns folder, because iCloud can sync them.

### Releases

Asked for by the GM on 2026-12-27: the example is tagged for each release too, so **Try the example** gets a version that the app can open. The steps are under "Make a release" in `README.md`.

- **Both repositories get the same tag**, such as `v0.2.0`, after `Version` in `app/CampaignLoom.csproj`.
- The app downloads the example at the newest tag that isn't newer than itself. If a tag was forgotten, it gets the one before it. If no tag fits, it gets the newest files.
- So the example's `main` can move to a new format or use new things together with the app. Installed versions keep the example they were made with.
- **Tag the example before the app is published**, and never move or delete a tag that an installed app uses. To correct the example for an older app, release a new version of the app.

Asked for by the GM on 2026-12-27: a GitHub action makes the release, `.github/workflows/release.yml`.

- **The GM starts it by hand, and it goes all the way**: tests on three systems, the installers, a try of each one, the release and the landing page. It isn't started by a merge,
  because a release can't be taken back once testers have it.
- **Fixes and previews of the next version can exist side by side**, asked for by the GM on 2026-12-31: fixes to 0.3 are 0.3.x, and unfinished work is 0.4.0-preview.x. `main` has the next version.
  A fix is made on `main`, and then copied to a branch such as `release/0.3`, which makes releases but no previews. The landing page and the mark "Latest" go by the highest version, not by the last one published.
  Somebody with a preview of 0.4 isn't offered 0.3.x, because that is older. They get the fix with the next preview.
- **Every installer is installed and used before it is published**, on a clean Windows PC or a Mac of its own kind, with no other Git in reach. `installer/try.mjs` makes the example campaign in a
  browser. The run also starts the app twice, quits it and starts it again.
- What no run can try: the warnings about an unsigned installer, signing in to Claude or GitHub, and downloading an update from GitHub itself. Updating is tried from a folder.
- The notes are `installer/notes/<version>.md` and then `every-release.md`, so they are reviewed in a pull request. Its name on GitHub starts with the version, and it is the latest release there. Only versions with a "-" are marked as pre-releases: previews, and the release for Apple chips.
- **It releases the example with the same version, just before the app**, also when the example hasn't changed. The GM asked for the two to stay in sync. If the example already has that version, it is left alone.
- The access GitHub gives each run doesn't reach the example's repository. So there is one secret, `EXAMPLE_TOKEN`, which can only write to that one. Without it, the run stops before it builds anything.
- **Pull requests build no installers**, only a release and a preview do. The GM asked for that on 2026-12-27. The cost is that a change that breaks an installer can go unnoticed until it is merged. A rehearsal, on any branch, finds it earlier.
- **A release doesn't wait for the Apple-chip installer** (`apple-chip.yml`), also asked for that day. GitHub cancels a job that has waited 15 minutes or more for a free Mac, and that happened to
  3 of the first 7 of those jobs, while Intel Macs were always free. It is a run of its own after the release, so it can be repeated alone, and a build that is really broken shows as failed.
- **The Apple-chip installer has a release of its own**, such as `v0.2.2-apple-chip`, at the same commit. The repository has immutable releases, so that nobody can swap a file that testers
  download, and that also means that none can be added later. 0.2.2 was the first to run into that. Its list of versions for updates, `releases.osx-arm64.json`, is there too.
  It is built with the workflow at the release's tag. The one on `main` can be newer than the code, which is why the first try with a release of its own failed.
  The release makes that tag too, because GitHub refuses a workflow that tags an older commit once the workflow files on `main` have changed. That stopped the second try.
- So that installer can be missing for a while. `installer/notes/write.sh` and `site.yml` leave out its download until its release is there. Lines for the one case or the other start with
  `<!-- with-apple-chip -->` or `<!-- without-apple-chip -->`.
- The Mac tests run on an Intel Mac for the same reason. The Apple-chip app itself is only tried by its installer's run.
- **Tests on each system**: all of them run on Linux, and the slow Windows and Mac runners get only those that could turn out differently there. Asked for by the GM on 2026-12-31. Before that, a run took
  8 minutes on the Mac and 4 on Windows, against 1 on Linux, mostly because the tests start Git a lot and that is slow there.
  - A test is marked with `[Trait(Also.On, Also.Windows)]`, `[Trait(Also.On, Also.Mac)]` or both: see `tests/Also.cs`. **Mark a new one** if what it checks has code for one system in it, or depends on how
    a system starts programs, keeps a single copy running, opens ports, or treats paths, links, locked or read-only files and line endings. Everything else is left unmarked.
  - **Syncing with Git that works on Linux is assumed to work on a Mac**, decided by the GM that day. Windows keeps a few of those tests, for file names, line endings and Git's read-only files.
  - A release runs the same tests, and also installs and uses the app on both systems.
  - The log names each test as it ends, and a test that takes over 3 minutes is stopped and named.

### The landing page

Asked for by the GM on 2026-12-27: campaignloom.net is where a GM who isn't a developer finds the app. It is plain HTML in `site/`, on GitHub Pages.

- **There are three pages**, so the front page isn't one long scroll. `index.html` says what the app is for. `features.html`, asked for by the GM on 2026-12-28, shows each feature with a picture. Say something
  new there first, and on the front page only if it changes what the app is for. `download.html`, asked for on 2026-12-31, has the installers and how to install them. All use `style.css`.
- **Installers and version numbers are only in `download.html`**, because that is the only file the workflow fills in. The other pages link to it.
- **Windows and Mac get equal buttons**, with GitHub beside them. The front page offers the download, the web app and GitHub. Wherever it offers the web app, it says that it has no AI.
- **It never tells anyone to turn off Smart App Control.** Microsoft has no exception for one app, so an unsigned installer can't get past it. The page says so, suggests the web app, and says what turning it off costs.
- **`features.html` says what uses AI and what doesn't**, side by side, and the front page says that the app works without it. Keep both lists true when a feature is added.
- It warns about the unsigned installer beside the download, and says this is an early test. Search engines are asked to leave it out until the public release.
- Its pictures and names are only from the example campaign, never from a real one.
- It loads nothing from other sites, and has no scripts, cookies or visitor counting. The fonts are in `site/fonts`.
- **`trial/` is a temporary test**, and not part of the app or the landing page. It checks what phones can do at a table with no internet, before the app is built around that. Nothing links to it.
  It has scripts and keeps a copy of itself on the device, but loads nothing from other sites and sends nothing. `trial/table.cs` in the repository is the laptop's side of it. Remove both once the results are in.
- The web app is in its folder `app/`: see "The web app". The players' page is `play/`: see "Players".
- `.github/workflows/site.yml` publishes it, and stops if the download link doesn't work. So a version on the page is always one that a GM can get.
  It fills in the newest release, so the version in `site/download.html` itself can be older.
- **Browsers keep each file for 10 minutes**, which GitHub Pages decides. So `site.yml` adds what is in a style or picture to its address, as `style.css?v=…`, and a new page never gets the old style. The page itself can
  still be up to 10 minutes old. `play/` and `app/` don't need this: their service workers keep a complete set of files, and replace it as a whole.

### Updating

Asked for by the GM on 2026-12-28: the app updates from inside. The code is `app/AppUpdates.cs`, with the page `/updates`. It isn't `Campaigns/Updates.cs`, which is about the campaigns' files.

- **Three steps, and the GM starts the last two.** The app looks for a new version, downloads it (about 110 MB) while the GM goes on working, and restarts into it. It never downloads or installs anything by itself,
  because an update in the middle of a session would be worse than a late one.
- **It looks by itself when the first page is opened**, every 12 hours at most, and the GM can turn that off. It only asks GitHub for the list of releases and sends nothing about the GM. If that fails, nothing is said unless
  the GM pressed the button. News is only on the first page and never in a campaign, so it isn't in the way at the table.
- **It ignores the mark "pre-release"**, because the release for Apple chips has it, and so do all releases before 0.3.0. Previews are told apart by their version: see "Previews".
- An installed app only looks at releases that have a list for its own channel, such as `releases.osx-arm64.json`. So an Apple-chip Mac finds the release of its own, and other computers skip that one.
  Only the newest 10 that fit are looked at. The code is `app/GitHubReleases.cs`.
- **The app stops first, and Velopack replaces the folder after that.** `Install` is the last thing the process does, when Git is finished, because an open file or a running Git keeps Windows from replacing the folder.
  Velopack tries that for 10 seconds, and starts the old version again if it can't. `updates.json`, with the app's settings, says which version was tried, so the next start can say whether it worked.
- The tab stays open on a page that waits, and shows the app again. After an update, the app opens the browser itself only if no page has asked for it within 10 seconds.
- Text that isn't saved in another tab is lost, as with quitting. The page says so, and warns if the AI is still answering.
- **A new campaign format is announced before the download.** The build scripts add `<!-- campaign-format: 3 -->` to the notes from `CampaignStore.Format`. If the new version's number is higher, the page says that
  older versions can't open the campaigns afterwards, and to update every computer.
- What's new comes from `installer/notes/<version>.md`, which the build puts in the package.
- Run from its source, the app says to use Git instead.
- 0.2.2 and older can't do this, so those have to be updated with the installer once.
- **On a Mac, the first update asks for an administrator's password**, because the installer made the app belong to the system. After that it belongs to the GM, so later ones shouldn't ask.
  GitHub's Macs can't answer that window, so the try there starts with an app that belongs to the user.
- The downloads are checked against the list on GitHub, but nothing is signed yet. Windows' Smart App Control can block an unsigned update as it can block the installer.
- In the rehearsal of 2026-12-28 the restart took 3 to 8 seconds on Windows and an Apple chip. On GitHub's Intel Macs, Velopack waits 1.5 to 5 minutes before it begins to unpack. On 2026-12-31, half a minute into the wait, its
  progress window was waiting for macOS to give it a standard icon. Turning off Spotlight, or asking for that icon earlier, didn't end the wait. Whether Intel Macs that people use wait too isn't known.
- **To try it**, a release and a rehearsal build the same app twice, the second time as 99.0.0 (`TRY_UPDATE_TO`). `installer/try-update.mjs` then updates the installed app in a browser. `--Updates=FOLDER` makes the
  app look in a folder and not on GitHub.

### Previews

Asked for by the GM on 2026-12-28: builds between releases, for the GM's own computer and whoever else wants them, without getting in the way of the releases. `.github/workflows/preview.yml` makes them.

- **Each merge that changes the app makes one**, once the tests on `main` have passed. Changes to only the landing page, the tests, the documents or the release notes don't, and the next preview takes them along. If more is merged meanwhile, only the newest is built.
  Nobody has to start it, unlike a release, because only those who asked for previews get it. It is installed, tried and updated first, like a release.
- **The version is the next one with `-preview.` and a number**, such as `0.2.3-preview.4`. That is newer than 0.2.2 and older than 0.2.3, so a preview leads to its release by itself. If `Version` in
  `app/CampaignLoom.csproj` is released already, the last of its numbers goes up by one. `installer/preview.sh` works that out, and lists what was merged since the last release as the notes.
- **A release never leads to a preview by itself.** The GM turns on **Offer previews too** on the Updates page, or installs a preview, which counts as wanting more of them. Turned off again, the app stays at the preview
  until a newer release is out. It doesn't go back, because the campaigns may already have a newer format.
- The mark "pre-release" on GitHub can't tell the two apart, because the release for Apple chips has it too, and so do all releases before 0.3.0. So the app, the landing page and the Apple-chip action all go by the version. The app also reads
  the newest 100 releases and not 10, or a row of previews would hide the newest release.
- A preview uses the same package name and channel as a release, so either installs over the other.
- **Previews are only for Windows.** GitHub is often short of Macs. On a Mac, the switch isn't there.
- The landing page offers the newest preview in small print, and only while it is ahead of the release. It is also under "Deployments" on GitHub.
- The example campaign gets no preview. A preview uses the example of the newest release, and updates it like any other campaign.

### Starting

Started from its icon, the app has no console window. The code is `app/Launch.cs`.

- **It opens the browser by itself**, once it is ready.
- **Closing the tab doesn't stop it.** The first page says so, and has **Quit Campaign Loom**. Quitting waits for Git to finish.
- **A second start shows the copy that is running**, also one started from a terminal. It never starts a second one, even while the first is moving the campaigns
  and doesn't answer.
- If it can't start, or another program uses port 5210, a small window says so. It doesn't take another port, because the browser keeps unsaved notes by address.
- A page that can't reach the app says so in the app's own words and colors, and loads again by itself once the app is back.
- `Desktop` in `app/appsettings.json` turns this on. `dotnet run` and Aspire use the development settings, where it is off and the terminal does these things.

## New campaigns

Asked for by the GM on 2026-12-27. **New campaign** on the first page makes one, empty or as a copy of the example.

- The example is copied, not forked. GitHub makes every fork of a public repository public, and a GM's notes would be too. The
  copy starts with a history of its own and no link back, so later changes to the example don't reach it.
- A campaign is put together in `library/.new-…` and moved into place once it is complete. The store skips folders that start
  with a dot. A folder that is already there is never written to. The code is `Campaigns/NewCampaigns.cs`.
- It gets a Git repository and a first snapshot. If it isn't on GitHub, the top bar says it is on this PC, and its Sync page offers to put it there.
- A throwaway copy of the app can't make campaigns, because they would be deleted with it.
- `ExampleCampaign` in `app/appsettings.json` says where the example is downloaded from. The app takes the version of it that fits: see "Releases".

### Git

Decided by the GM on 2026-12-27: the app brings its own Git, so a GM never has to install it.

- The build for Windows, `dotnet publish app -c Release -r win-x64 --self-contained`, puts Git for Windows' minimal version in a `git` folder beside the app. It comes from the
  project's own package on NuGet, and its version is in `app/CampaignLoom.csproj`. Update it there when Git has a security fix. The credential manager is left out, which saves about 55 MB.
- The PC's own Git comes first if it is version 2.31 or later, because campaigns that the GM cloned use the sign-in it keeps. An older one would ignore the app's sign-in.
- The Mac installers bring the Git that GitHub Desktop uses, from [dugite-native](https://github.com/desktop/dugite-native). Its address and checksums are in `installer/build-mac.sh`. The Mac's
  own Git comes first here too: Homebrew's, or Apple's if its developer tools are installed. Without them, Apple's `/usr/bin/git` only offers to install them, so the app doesn't touch it.
- Running from the source code, with `dotnet run`, uses the PC's Git.
- Git is under the GPL, version 2. Its license is in the `git` folder, and the notices for a release have to say where its source is.
- Claude Code doesn't need Git either.

### Connecting GitHub

The app has a GitHub App. The GM chose that because they want to host Campaign Loom or hand it out as an installable app one day, and one GitHub App can
serve both. It reaches only the repositories each GM picks and the ones it makes. The code is `Modules/GitHub/GitHubAccount.cs`.

- On a PC, the GM signs in by entering a code on GitHub, which needs no secret in the public code. A hosted version would keep a secret on its server.
- Its permissions are Contents and Repository creation, both read and write. Tested on 2026-12-27 with a personal account: that is enough to make a private
  repository and send to it, also when the app is installed for selected repositories only.
- The sign-in lasts eight hours and is renewed by the app. After about six months without use, the GM connects again.
- It is kept encrypted in the Windows account's own app data, outside the campaigns and the app's folder. It is never logged, never given to Claude, and
  passed to Git in a way that other programs can't read from the command line and that only works for github.com.
- The campaign is finished on this PC first. A problem with GitHub never loses it, and trying again goes on where it stopped.
- The app makes only private repositories, never deletes one, and never sends a new campaign to one that isn't empty.
- A campaign put on GitHub this way has `gmstudio.signin = github` in its own Git settings on this PC, and syncs with this sign-in. Any other campaign
  keeps using the PC's own Git sign-in.
- If Git has no name and email on this PC, snapshots use the GitHub name and GitHub's private address. Without GitHub they use "Campaign Loom" and an address
  that can't belong to anyone, until GitHub is connected.
- The app was called GM Studio until 2026-12-27, and Fractal Stories for a few hours after that. Some names it saves on a PC still have the oldest one and have to stay:
  `gmstudio.signin`, and `gm-studio:notes` in the browser. Changing them would lose sync settings or unsaved notes. The `X-Gm-Studio` header stays
  too, because a browser can still have the older `notes.js`.
- Each name had a GitHub App of its own. A new GitHub App can't use an earlier one's sign-in, or the repositories the earlier one made: the GM connects again and
  lets the new one use them.
- `GitHub:ClientId` in `app/appsettings.json` isn't a secret. Without one, nothing about connecting GitHub is shown. Someone who shares a changed version should use
  their own. `GitHub:AppName` is the name in the GitHub App's address, and makes the link to install it exact.
- Not built: making a repository that an organization owns.

### Importing and deleting

Asked for by the GM on 2026-12-27: import a campaign from GitHub, and delete the copy on this PC.

- **Import from GitHub** lists the repositories the GM lets the app use, also other people's, if they have a `campaign.md`. One that GitHub won't open is
  counted on the page, so a campaign is never missing without a word.
- An imported campaign comes with its whole history and syncs with the same repository, using the app's sign-in. It is put together out of sight like a new
  one. If its folder name is taken, it gets a number. A repository that is already on this PC isn't imported twice.
- It can come from someone else, so links to other files are switched off in its Git settings (`core.symlinks`).
- **Deleting** is only for this PC. Nothing in the app deletes a repository on GitHub.
- The app asks GitHub first. It calls a campaign safe to delete only if GitHub answered and has every file and every snapshot, on all branches. Files that
  Git was told to leave out count too. Otherwise the page lists what would be lost, and the GM has to type the campaign's name.
- Chats and backups are never on GitHub, so they are always deleted, and the page says so.
- It only counts for what the GM was shown. The app checks again right before, and deletes nothing if something has changed.
- The folder leaves the library in one step and is deleted after that. If Windows is still using it, nothing is deleted. A reply from Claude that arrives
  later doesn't bring the folder back.

### Copies in a file

Asked for by the GM on 2026-12-27: a way to "save as" on the PC, so a campaign has a backup without GitHub. The code is `Campaigns/Copies.cs`.

- **Save a copy**, on the Sync page and on the page that deletes a campaign, puts the whole campaign in one zip file: its files, changes that aren't in a
  snapshot, chats, backups and history. It is one file, not a folder, because a synced folder can damage a Git repository and one file can't be copied by halves.
- The browser asks where to save it, in Edge and Chrome. Other browsers put it with their downloads.
- The app reads the file back before it hands it over: every file by checksum, and the history by loading it in an empty repository.
- The history is a Git bundle, `.studio/history.bundle`, with the snapshots of the branch in use. The `.git` folder itself is never in a copy, and never taken out of
  one, because its settings can run programs and a copy can come from someone else. File names that lead out of the campaign's folder are refused too.
- **Open a copy**, on the first page, makes it a campaign of its own. It never replaces one, and gets "(copy)" after its name if that name is taken.
- It isn't tied to the original's repository on GitHub. Otherwise the next sync would bring in everything newer, which undoes going back to a copy.
- Claude Code's conversations aren't shared with the original. A chat goes on from the messages the app kept.
- A copy has the GM's secrets and chats in it, and the page says so. The app never makes one by itself.

## Between sessions

Every thread has a page that can be opened at any time, with no session in progress. The GM edits it
there, and can talk it through with Claude.

- That chat starts with the thread, its journal and notes, the threads linked to it, open questions, and canon or
  prep or working canon elsewhere that uses its name or an alias. Only that thread's own ideas are in it, and nothing retired.
- "Claude can see" lists all of it, each part labeled. The GM can take parts out and add anything else: an entry,
  a whole thread or a session. The list and what Claude is told come from the same code, so they always match.
  The thread's own summary and the open questions always stay in.
- Taking something out doesn't erase it from a chat where Claude already read it. The app says so, and a new chat
  starts clean.
- A thread can have several chats. Each remembers its own choices, can be started from one entry, and can be closed
  and reopened.
- Claude's suggestions wait in the chat until the GM keeps or dismisses them. A kept one becomes an
  `idea`. The GM can move a fact between `idea`, `prepped`, `working`, early `canon` and `retired`. What play
  established can't be changed there; that stays with the debrief.
- The page is a journal. The GM writes an entry, then selects any part of it to make it an idea, prep, working canon or canon. The part
  is crossed out where it was and links to what it became, and that links back. The chat gets the entry without
  the crossed-out part, and the new version instead. Session steps never see journal entries unless the GM adds them.
- A session has a journal too. Text promoted from it goes to a thread the GM picks.
- If the selected words are close to a live idea, prep or canon, that one is shown first. The GM can point to it
  or add a second one. The check compares words only, so it misses the same idea said in other words.
- Canon is shown in the journal under the session that made it. This is worked out from the entries, not stored.
- An entry is saved with its own button. Until then its text is kept in the browser and survives a reload.
- If a fact came from a session's concept, changing it here changes that plan too, so the two never
  disagree.
- Every session step is told who the player characters are and what is canon about them. Prep about
  a character is used in the concept only if the GM picks that character's thread.

## Where the chat runs

Inside the web app. The app runs the installed Claude Code in the background, one turn at a time,
using the GM's own sign-in.

- Every session step's chat can also be given more by the GM, labeled the same way. What the step gets on its own
  doesn't change, and can't be taken out.
- Each step has its own instructions (`app/Steps/<step>.md`) and its own conversation, so no step
  inherits another step's chatter.
- Claude gets no file tools. If it could read the folder it would find retired ideas; if it could
  write, it could create canon. The app sends it a brief and takes back proposals the GM confirms.
- Each person who runs the app uses the Claude Code on their own PC, unmodified, with their own sign-in. The app never
  asks for, stores or passes on a sign-in. Anthropic doesn't let an app offer claude.ai login itself or send other people's
  requests through one person's plan, so a hosted version would need API keys. Only what is behind
  `IChatProvider` would change.
- **Every screen asks in one way**, since 2026-12-28: `Assistant` in `app/Chat/Assistant.cs`. It names the step, gives the brief, what was said before and the new message, each apart, and
  doesn't know which AI answers. `ChosenAi` passes it to the one the GM uses: see "Choosing who answers".
- **A step with a block also has a form**, `app/Steps/<step>.json`, for an AI that can be held to one. It is for what the block holds.
  Change it together with the step's instructions. Claude doesn't need it.
- What an AI needs to go on with a chat is saved with the name of that AI. Another one ignores it and starts from the messages, so a chat survives a change of AI.
- The app has no sign-in, so it answers only requests addressed to this PC: `AllowedHosts` in `app/appsettings.json`. Without
  that, a website could point its own address at this PC and read a campaign through the GM's browser.

## Choosing who answers

Asked for by the GM on 2026-12-30: several AIs can be set up at once, each with several models, and the GM chooses in the chat.

- **Every AI is a module, also Claude.** Each has an `IAi`, a switch, and a settings page made with `AiSettings`: Connection, Models, Where your words go. None is special. `FirstAi` is only there because what was saved without a name is from Claude.
- **The GM chooses the model where they ask**, with `AiPicker`: in the chats, a brainstorm and at the table. Anything new that asks has it too. It has the models the GM picked, and a search. At OpenRouter, the search also finds the others.
- **The GM picks which models a chat offers**, on the settings page of each AI, in the same way for all: **Add** and **Remove**. Asked for on 2026-12-31. Claude has all of its models until one is taken out. The list opens at once,
  because `IAi.Mine` never asks a server. Only a search may take time (`IAi.Find`). A local model stays in the list while its program is off, and asking it then says so. The settings pages don't choose who answers, except with a button that says it.
- **It is one button in the message box**, with the model's name, where it runs and an arrow. The GM picked this from three mockups on 2026-12-30, because names in a line of text didn't look like something to press. In the list, each model is a row with **Use**, or a check mark.
- **Several can answer at once** in a chat or a brainstorm. Each answer has its model's name and its own Stop, and stands beneath its question, also when a later one was ready first. The box is always free. A question that fails or is stopped goes back
  to the box if that is empty, and otherwise stays with "Ask again" and "Remove". An AI can only go on from its own saved conversation if nothing else was asked meanwhile; otherwise it starts from the messages. At the table there is one question at a time.
- **A chat message keeps the model and where it ran**, `Model` and `From`, in the chat's file. Older messages have none, and an older app ignores them.
- **The choice is for the whole app**, in `ai.json` with the app's own settings, so every button says the same name. Each AI keeps its own model in its own file. A chat goes on with another AI from its messages.
- **The one the GM chose stays the one**, also when it can't answer. It says why, and no other AI gets the GM's words instead. Only if its feature is turned off does the first other one that is ready take over.
- **One switch turns all AI off**, on the first page, asked for by the GM on 2026-12-31. It is `Off` in `ai.json`, and what the GM set up stays. The app is then as if there were no AI, and nothing is sent.
- **The page AI** (`/ai`) has every AI with its switch, its settings and where the GM's words go (`IAi.Goes`), and what any AI gets. The page Features has the other modules, with the same bar for AI. A new AI has to say where the words go.

## Setting up Claude, or going without

Asked for by the GM on 2026-12-27: many people in this hobby don't want AI, so the app has to be useful without it and clear about what uses it.

- **Claude can be turned off** on the page AI, like any other. With none in use, the chat and everything else that uses one isn't shown. Chats are kept.
  It is only in use once Claude Code is on the PC, so a new GM isn't shown buttons that don't work. A GM who turned it off before 2026-12-30, on its own page, still has it off.
- **Whatever uses AI says Claude**, or the name of the AI used instead, on its button, usually after a ✦, or is in the chat. Anything new that uses it has to do the same, and check `ChosenAi.On`. A test looks for the name on every step with Claude off.
- **The page Claude sets it up in two steps**, install and sign in. Each opens a window the GM can see, which runs Anthropic's own installer or `claude auth login`, and the page
  goes on by itself once `claude auth status` says it worked. The app reads only whether somebody is signed in. Both kinds of account are offered, and a GM who signs in another way can.
- A Claude Code older than 2.1.79 is only asked for its version, and the page offers to update it. Before 2.1.41 it doesn't know `auth`, and would send those words to Claude as a message.
- The app looks for Claude Code first where Anthropic's installer puts it, because that copy keeps itself up to date. After that comes the PATH as Windows has it now, not as it was when the app started. The GM can give the path instead.
- The GM's choices are in `claude.json` with the app's own settings, and apply at once. `Claude:Path` and `Claude:Model` in `app/appsettings.json` are only what is used until then.
  The usual model is `sonnet`, a name Claude Code keeps pointing at its newest Sonnet, so the app doesn't stop working when a model is retired.
- Every problem with Claude has a link to that page. No message in the app sends the GM to a terminal or a file.
- **The guide** (`/guide`) explains the app's words on one page. Change it when a word or step changes.

## Local AI

Asked for by the GM on 2026-12-28, for version 0.3: a GM can use a model on their own PC instead of Claude. It is a module, `LocalAi`, and a `Trial` until it is finished.

- **The app connects to Ollama or LM Studio** if the GM has one of them. It installs neither, and starts neither. Bringing a server along with the app comes later.
- **Nothing leaves the PC.** Only an address on this PC is accepted, without a proxy or redirects. Ollama also lists models that run on its makers' computers. Those are left out, and
  the list is read again before every question.
- **The model gets the whole conversation each time**, because a local server keeps none. The oldest messages are left out when it gets too long. A brief that is too long is never cut: the GM is told.
- **Ollama is asked in its own way**, `/api/chat`. The shared way can't set how much a model reads at once, and Ollama's usual amount is too small for a brief. LM Studio is asked in the shared way,
  after the app has loaded the model with enough room, because LM Studio by itself gives it half. A model that was already loaded with too little room is used as it is, because a second copy may not fit on the
  graphics card. The page then asks the GM to eject it.
- **The page keeps looking** every few seconds while the chosen server doesn't answer, or while none does. LM Studio can be open with its server off, and the page says so.
- **In a chat, a local model is asked twice**: for the reply, and then for the block that belongs to it, held to the form. Asked for both at once, Gemma's replies often broke off in the middle, and
  ideas were often in the reply but not in the block. Without a form, the block itself was wrong in 1 to 5 of 14 answers. A screen that uses only the block asks only for that.
  A model that writes only the block in its reply gets a short sentence in its place, because an empty message would look like nothing happened.
- **Two versions of a model never have the same name.** The size is always in it. If that isn't enough, how it was packed is added, such as Q4 or Q8, then the program, then the name the program uses. A name that was unique gets longer when another like it is added.
- **A local model answers one question at a time**, and the next waits. Two at once would share the room for reading, or load a second model that doesn't fit on the graphics card.
- The choice is in `local-ai.json` with the app's own settings, and the page is `/local-ai`.
- **Screens and saved ideas say which AI it was**, by a short name such as Gemma 4 12B. A new screen uses `ChosenAi.Name` for the one that answers now, and `Entry.Writer` or `Session.WriterOf` for what was written earlier.
- What another AI wrote has `source: claude`, like Claude's, and its name in `ai`. An older app reads any other source as the GM's own words, so it couldn't be there. In a session, `ai` is a list at the top
  of the file, by piece, thread or draft, because an older app can't read a new field deeper down. So the format number stays the same, and campaigns need no update.

## OpenRouter

Asked for by the GM on 2026-12-28, for version 0.3: a GM can bring their own key, and OpenRouter is the way to do it, because one account reaches the models of many companies. It is a module, `OpenRouter`, and
a `Trial` until it is finished. It is chosen like any other AI, and what it writes says so in the same way.

- **The GM connects on OpenRouter's own page**, and comes back to `/openrouter` with a code. The app gets the key for that code with a secret that never left it, so a code from someone else isn't accepted.
  A GM can also paste a key they made there.
- **The key is encrypted** in `openrouter-key` with the app's own settings, like the GitHub sign-in, and never in a campaign. On Windows only the GM's account can read it. On a Mac, other programs that run under the GM's
  account could, because what unlocks it is a plain file. The Mac's Keychain would be better. No screen, message or address shows the key.
- **Only companies that don't keep what they are sent for training** may answer: every question asks OpenRouter for that. So a few models, mostly free ones, can't be used.
- **OpenRouter isn't told which app is asking.** It would list the app in public, with how much it is used.
- **The model is asked once**, for the reply with its block, like Claude. The forms are only for local models.
- **It costs the GM money.** The page shows each model's price, what the key has spent, and where to limit it. An answer can't get longer than 16,000 tokens, and a question with its chat not longer than about 100,000. The oldest messages go first.
- **The GM keeps a list of their own models**, because OpenRouter has hundreds. A model that is chosen from the search joins it. The list is in `openrouter.json`, with names and prices, so the app can show it without asking OpenRouter.
- **Only models that read text and write nothing else are listed.** One that also makes sound or pictures can refuse a chat, as Google's Lyria did when the GM tried it.

## Feedback

Asked for by the GM on 2026-12-27: a GM can report a bug or an idea from the app, with their own GitHub account. Collecting usage information was put off.

- **Send feedback** (`/feedback`) is linked from the first page, the guide and the message shown when a page stops working. The code is `app/Feedback.cs` and `Components/Pages/FeedbackPage.razor`.
- **The app sends nothing itself.** It opens GitHub's own page for a new issue with the text filled in, and the GM creates it there. So the GM sees all of it first, and the app's GitHub sign-in
  isn't used: sending with it would need permission to write issues, which every GM would have to grant for their campaigns too.
- **Issues are public**, and the page says so before the GM writes. Only what the GM typed goes in, and for a bug the versions of the app and the system. Never add anything from a campaign,
  and that includes error messages, because some hold file names.
- GitHub shows an error if somebody who can't label issues follows a link with labels, so the title starts with `Bug:` or `Idea:` instead.
- Text that is too long for an address isn't cut. The page asks the GM to shorten it.
- `Feedback` in `app/appsettings.json` is the list it goes to. Someone who shares a changed version should use their own, or leave it empty.

## Draft: journals and working canon

Built, approved by the GM on 2026-12-26: entry files, writing entries, promoting part of one, chats with chosen context,
the workspace, At the table, working canon and early canon. Not built: `explains`, table feedback, a
likelihood rating. This part keeps how it was decided. It comes from the GM's handwritten "Thread UI"
page and the brainstorm that followed, both on 2026-12-25. Everything above describes the app as
it is, and wins where the two differ. Each part keeps what the GM said apart from what Claude proposed, and a proposal is not a
decision.

### Threads as journals

From the GM's sketch:

- The page has three columns: topics organized in folders, the active sheet, and connecting threads.
- The active sheet has the front matter, then a summary, then entries with the newest first. Each entry has
  a box that opens options, including a status.
- Connecting threads are split into *mentioned* and *recommended*.
- The goal is to write entries naturally, then select or edit them to become ideas, prep or canon.
- Entries and threads can link to each other. Images can be embedded, generated or drawn in entries.
- Characters and enemies can be generated from descriptions.
- In session prep, each entry is an active idea being explored. It can have its own sub-conversation,
  outside the larger context that drives the interview.

Added by the GM in the brainstorm: a debrief can create entries.

Added by the GM when asked about the sketch:

- The GM can chat with Claude about each element. The chat probably goes in a sidebar, where different
  sections can be added as context and there can be different conversations, like Claude Code in VS Code.
- The session interview and prep use a very similar interface. Each idea or thread can be explored on its
  own, and the larger summary, the session prep, can be explored as a whole.
- The left column is for getting around threads, characters and resources. The GM can organize it at least
  somewhat organically.
- Some of the summary is generated, and the GM can revise and edit it.
- It should be possible to promote a selected piece of an entry.

Suggested by Claude, and agreed by the GM on 2026-12-26 as the starting point:

- Anything can be added to a chat as context. Each piece is labeled as an idea, prep or canon. Retired facts
  stay out unless the GM adds them.
- This changes today's rule that a step's chat never sees ideas or other steps' work. The labels, and the GM
  choosing what to add, are what keep discarded ideas from leaking forward.

Decided by the GM on 2026-12-26:

- When a piece of an entry is promoted, the entry stays whole and that piece is marked as superseded. History
  is kept, and an idea that was already taken, in part or in full, must not be added twice by accident.
- At the table the GM wants a slimmer view, closer to the earlier session prep page (the tabbed viewer made by
  the gm-prep-studio skill): the NPCs, secrets, quick notes, and chat about different elements.
- Each campaign gets its own private repository. This is to be settled before journals are built, so the files
  move only once. Moved on 2026-12-26: the 14 facts there were became 14 entries, with
  the same text, states and links.
- Resources start with maps, handouts, stat blocks and rules references. This is a first cut. Since format 2 those are entries.
- The GM wants to see an SVG mockup before anything is built: `docs/mockups/workspace.svg` and
  `docs/mockups/table.svg`. The GM is happy with both as a starting point, including the crossed-out text. The
  link between crossed-out text and what it became has to stand out, and it was redrawn for review.

Proposed by Claude:

- A debrief adds an entry to each thread it touched, so a thread reads as its own history.
- The superseded piece links to what it became. Claude is told the new item and not the old wording. If the GM
  promotes something close to an existing item, the app shows that item first.

### Entry files

Decided by the GM on 2026-12-26: each journal entry is its own file. That makes it easier to change the status
of one entry, and to fork or supersede it. The rest of this part is Claude's proposal for how that looks.

```
library/<campaign>/
  campaign.md
  sessions/   threads/
  entries/    2026-12-25-freeing-the-lord.md
              2026-12-26-the-lords-signet.md
```

All entries sit in one folder, named by date and a few words. The file name is the entry's identity, so it
doesn't change when the entry is reworded. `on` says which pages show it, so an entry can be on a thread and a
session at once, and moving it means changing one line. The examples are sample text, not campaign facts.

The entry as written, with one passage promoted:

```markdown
---
type: entry
on: [threads/winter-vale]
written: 2026-12-25T18:40:00
source: gm              # gm | claude | table, as for facts. For another AI it is claude too, with its name in `ai`
---
The old Lord can't simply be freed. ~~The clerks keep something of his that he won't leave without.~~
[[entries/2026-12-26-the-lords-signet]] Not sure yet if the party can find that out before they reach him.
```

What the passage became:

```markdown
---
type: entry
on: [threads/winter-vale, sessions/s16]
written: 2026-12-26T14:05:00
source: gm
state: prepped          # idea | prepped | working | canon | retired. No state means it is only a note
from: entries/2026-12-25-freeing-the-lord
known_by: []            # nobody but the GM
---
The clerks hold the Lord's signet, and he won't leave without it.
```

An entry with a state can also have `session`, `known_by`, `depends_on` and `replaces`.
Canon marked before play has `early: true`, and that is what the flag is based on. A missing `session` isn't enough,
because older canon can lack one.

| What the GM does | New entry | Old entry |
|:--|:--|:--|
| Promote a passage | Gets a state, and `from` | Keeps all its words. The passage is marked as superseded |
| Promote a whole entry | None | Gets a state |
| Fork | A copy to change, with `fork_of` | Unchanged, and still live |
| Supersede a whole entry | Has `replaces` | Becomes `retired`, and keeps its words |

- **A superseded passage** is strikethrough (Markdown, or `<del>` in HTML and around tables) followed straight away by a link to an entry whose `from`
  is this file. It stays readable in any editor. Strikethrough without that link is only the GM's own
  crossing-out. A passage that runs over several paragraphs is marked in each one.
- **The page shows the new entry's state now**, such as "Now prep". The state isn't written into the old file, so
  the label can't go stale.
- **Each connection is written once in the front matter**, on the newer entry. "Became" is worked out from the
  files, like backlinks.
- **Claude is not given superseded passages or retired entries**, unless the GM adds them. It gets the newer
  entry with its label, so an idea already taken isn't offered again.
- Backups copy `threads/`, `sessions/` and `entries/`.
- Built so far: entries with and without a state, `from`, promoting part of an entry or all of it, and links both
  ways, `working` and early canon, showing an entry on several pages, replacing and forking.

### How settled, and who knows

The GM said:

- Something can be marked canon before it reaches the table. The app should flag it, because it is more
  likely to be prep.
- Some prep is a GM secret that informs how a character is played. Even if it is never mentioned, it is
  effectively canon. Other prep won't live past the session.
- "Canon, but the players don't know" is the working canon. It can change as long as nothing is
  contradicted.
- Still being considered: a rating on prep for how likely it is to become canon.

Proposed by Claude: treat this as two separate questions.

| How settled is it? | Meaning |
|:--|:--|
| Idea | A possibility |
| Prep | Made for a session. Can lapse if unused |
| Working canon | True in the world and shaping play. Can still change |
| Canon | Established, usually at the table. Marking it early is allowed and flagged |

*Who knows it* stays in `known_by`. A reveal changes who knows a fact, not whether it is true. To tell
prep from working canon, ask: "If this never comes up, is it still true?"

Both are now built, as the mockups show them. The project's own canon rule still says that only play makes canon.

### Changing something already true

The GM said:

- A proposed change should be rated on whether it fits the world, could be made to fit, or has a reasonable
  explanation. The sketch asks for the same thing for ideas and prep: a rating of whether they fit the
  story, with an explanation of the rating.
- Working canon used to play a character can change if the new version still maps to the character's
  behavior. If an NPC disliked the party for one reason, that can become another reason, provided the
  players don't know the first one yet.
- Hints, clues and guesses should be flagged, or the number of references counted, to show what has gained
  traction.

Proposed by Claude:

- A verdict with reasons instead of a number: *fits*, *fits with an explanation* (with plausible ones
  offered), or *breaks something* (naming what, and which threads rely on it).
- A new link, `explains`, from a secret to each moment it was behind. A replacement is checked against
  every one of those moments.
- A secret gets firmer with each moment it explains. That count could replace the guessed likelihood rating.
- A clue the players found counts as something they saw, so a new reason has to explain it. A guess is only
  flagged, since players can be wrong.
- The debrief asks "what was really behind that?", only for moments that seem to have a hidden reason.

### What resonated

The GM wants the debrief to ask what resonated with the players: what landed, what to pursue more, which
kinds of presentation and play they like, and what the group is tiring of and needs varied, so the GM can
pivot.

Agreed by the GM on 2026-12-26: taste is tracked for the group, with optional notes on a player.

Proposed by Claude:

- Keep this apart from canon, because it is about the table and not the world.
- Three signals: *traction* for a thread (how often it came up, and who raised it, with players raising it
  unprompted counting for more), *resonance* for a moment (what landed or fell flat, and with whom), and
  *table taste* (kinds of play the group enjoys or is tiring of, on its own page for each campaign).
- Three debrief questions, all skippable: What did the players light up at, or keep talking about
  afterwards? Where did the energy drop? Is anything starting to feel repetitive?
- Prep uses the answers, for example by suggesting a chase after three sessions heavy on negotiation.
- Claude treats all of it as the GM's impression. One quiet night doesn't mean someone is bored, and a
  thread with little traction may only need a better way in.

### Still open

- What are the two unlabeled boxes under the status in the sketch's options box?
- Can a thread sit in more than one place in the left column? For now it sits in one.
- Does a session prepared this way still go through separate steps, each with its own gate?
- Does prep get a likelihood rating, or does the count of moments a secret explains do that job?
- Does something marked canon early get checked again at the debrief? For now only if it was logged or in the plan.
- What carries back from an entry's sub-conversation to the interview? Today each step has one conversation.

## Draft: brainstorm first, organize after

Approved by the GM on 2026-12-27. All four steps are built. Each has a part of its own above. Organizing at the end of a debrief is not built.

The GM said: nobody jumps between threads to put each thing in its place while thinking. They brainstorm, to prepare or just because, and organize afterwards. Any
thread can be where a brainstorm starts, but what comes up in it has to be related out. Picking, promoting and superseding stay key.

- **A brainstorm** is a page of its own, with notes and replies in one stream. It can start anywhere, and that doesn't decide where its ideas go. It is saved with the
  campaign, including Claude's replies, so it is synced.
- **Each part says who wrote it**, and what is made from it keeps that. This prepares for several people working together.
- **Organize** shows the brainstorm beside a list of things to place: ideas on every page they are about, new pages, and replacements for what is there. The GM fills the
  list by selecting words, or asks Claude to. Nothing is saved until the GM accepts it, and it is an idea unless the GM picks something firmer.
- Claude leaves open what the GM hasn't decided. It suggests a summary only from prep, working canon and canon, so an idea can't slip in as a description.
- **Stat blocks, tables, maps, handouts and rules** become entries with a kind and a name, on a page or in a brainstorm. Their areas list every entry of that kind.
  Characters, places, storylines and items stay pages.
- **The chat pane stays**, for asking about things. Its chats stay on the PC, and one can be made a brainstorm.
- **It has to work without AI** as much as possible, and it has to be clear what uses it. Each step can be done by hand, and Claude only saves work.

Existing campaigns are updated automatically.

Build order: 1. entries on several pages, 2. stat blocks and the rest as entries, 3. brainstorms, 4. Organize, with replacing and forking.

## Modules

Decided by the GM on 2026-12-28: the app is one program made of modules, with a switch for each. This is for the GM's own workflow first. Modules made by other GMs come later.

- **A module is a folder** in `app/Modules/`, with one class that names it: see `Module.cs`. Everything in its namespace belongs to it, pages too. It is listed in `Module.All`.
- **What isn't a module is the core**: pages, entries, how certain something is, links, saving, and the screens that hold it together. It is always on.
- **The core doesn't know its modules.** A screen has a `Slot`, and each module that is on adds its own component there. Add a `Place` when a module needs a new one. What is inside a `Slot`
  shows when no module fills it. Modules don't use each other.
- **Services** that a module needs are registered in its `Register`. They are there while it is off too, so it can be turned on without a restart.
- **Tests** of one module are in `tests/Modules/<its folder>/`, so they can run on their own: `dotnet test tests --filter Modules.GitHub`.
- **`ModuleTests` keeps this true.** The core uses no module, and no module uses another.
- The file format stays in the core, with the kinds of pages in it. So a campaign reads and syncs the same whatever is turned off.
- It stays one project. Folders and the test do the job, and a project for each module would slow down every build and change.

**Sessions** is one module with a folder for each part: `Planning`, `AtTheTable` and `Debriefing`. Decided by the GM on 2026-12-28.

- What Claude is told in each step is in `SessionBrief.cs`.
- Every link to a session goes to one address, and the module opens the step it is on.
- With Sessions off, a campaign opens on a page with its name. Entries still say which session they are from, and a concept still follows the entries it uses.
- Only the debrief confirms that something happened in play. Without it, the GM can still mark an entry canon before play.

**Switches** are on the page Features, and those of AIs on the page AI. The first page has a row for each part of the app (`SettingRow`): what it is, how it is now, and its switch or buttons. A line of text with links looked unfinished to the GM.

- Choices are in `features.json` with the app's own settings, for every campaign on this PC. Only what differs from the usual is in it.
- Turning a module off hides it: its buttons, its lists and its pages. Nothing is deleted. A link to one of its pages says that it is turned off.
- **Something new can be merged before it is finished.** With `Trial`, it is off until the GM turns it on. Take `Trial` away once it is ready for everyone.
- `Features:brainstorming=false` in the settings or on the command line decides it instead, such as to try something out. `OnlyFeatures=github` turns on only
  the ones it names, and `OnlyFeatures=none` leaves just the core, also without Claude.

| Part | State |
|:--|:--|
| Brainstorming, with Organize | A module, with what Claude is told in it. The kind of page itself is in the core, because it is in the file format |
| GitHub: syncing, importing and the sign-in | A module. Saving on this PC and its history are the core |
| Claude | A module, on from the start: see "Choosing who answers". All screens reach it in one way: see "Where the chat runs" |
| Local AI: Ollama and LM Studio | A module that is still a trial: see "Local AI" |
| OpenRouter: the GM's own key | A module that is still a trial: see "OpenRouter" |
| Sessions: planning, At the table and the debrief | A module with one switch, because each works on what the one before it left in the session's file. The file itself is in the core |
| Players: handouts and their notes | A module that is still a trial: see "Players" |
| Making, importing and copying campaigns | Later |

## Technology

Decided by the GM on 2026-12-26: .NET 10, MudBlazor for the screens, and Aspire, so that putting the app online
later is easier. The app was converted the same day.

- **An update shows its own styles and scripts at once.** Every page loads them by `Urls.Asset`, which gives them another address in each version, and the app tells the browser to ask whether a file has changed.
  Without that, a browser kept the old styles after the update to 0.3.0-preview.2, and the first page fell apart until the GM pressed Ctrl+F5.
- **MudBlazor** 9.17 draws the controls. `Components/Theme.cs` holds the colors (see "Colors") and `Components/Controls.cs` the shared
  settings for buttons and boxes. New screens use these. The notes box stays a plain text box, because the browser
  owns the text while the GM types, so typing never waits for the app.
- **Aspire** 17.0 adds two small projects. `apphost/` describes what runs, and `defaults/` has the shared settings for
  health checks, logs and measurements. Those go only to the Aspire dashboard on the same PC.
- To start everything, run `aspire run` in the app folder. To start only the app, run `dotnet run --project app`.
  Either way it is at localhost:5210, and only this PC can open it. The port is in `app/Properties/launchSettings.json`.
- This needs the .NET 10 SDK and the Aspire command-line tool. It doesn't need Docker, because nothing runs in containers.

Hosting and sign-in are not being built now. Aspire describes and deploys the app, but doesn't solve these:

| Today | What online would need |
|:--|:--|
| Campaigns are files in a folder on the GM's PC | Storage that outlives a restart, such as a mounted disk or a clone of each campaign's repository, and a rule for edits made in two places |
| Chat starts the Claude Code installed on the PC, with the GM's own sign-in | Another way to reach Claude, such as the Claude API with its own key and cost, or the PC staying on to do that part |
| Only this PC can open the app, so there is no sign-in | Sign-in before anything is public, because campaigns hold GM secrets |
| Chats and backups sit in `.studio/`, outside Git | The same lasting, private storage |
| One copy of the app reads and writes the files | Either stay at one copy, or add locking |

To keep that possible, file access stays inside the campaign store, and starting Claude stays inside the runner.

## The web app

Asked for by the GM on 2026-12-29: Campaign Loom in a browser, on any device and without internet, because a table can be in the middle of nowhere. The code is in `web/`, and it is at campaignloom.net/app/.
It only read at first. On 2026-12-31 the GM asked for the normal app without the AI part, so since then **it has the PC app's own screens** and can do nearly everything they do.

- **It is Blazor WebAssembly**, so the same C# runs on the device. There is no server of ours. The service worker keeps the app itself on the device, so it opens with no connection.
- **What both apps need is the same file**, linked in `web/CampaignLoom.Web.csproj`: nearly all of `app/Campaigns/`, `app/Components/`, Sessions and Brainstorming, with their styles and scripts. Don't copy one of them.
  Saving with Git, the AI programs and the players' connection at the table need a PC, so they are left out. `web/Modules.cs` lists the modules it has.
- **What a shared screen needs from a PC goes through a small interface**, with one version in each app: `ISaving` (when the debrief is confirmed), `IMakesCampaigns` (a new campaign), `ISteps` (the AI's instructions).
  Every file the app writes goes through `CampaignStore.Write` or `Delete`, which is how the web app learns what to keep. `Address.Device` is "this PC" or "this device".
- **It reads GitHub directly, without Git** (`Download.cs`): the newest commit, its list of files, and then each file. Every file is checked against the name Git gives it, and only the ones that changed are fetched.
- **The browser's database keeps the campaigns** (`device.js`). An update replaces the old copy in one step, so an interrupted one changes nothing. To read a campaign, its files are put in a folder in memory, and
  `CampaignStore` reads that as on a PC (`Shelf.cs`).
- **Every change goes to that database at once.** Two tabs can have the same campaign open. A text that another tab changed first is never written over: that tab's version is shown, and the GM is told.
- **The GM can add a second place, and chooses which:** a private repository on GitHub, a folder on the PC, or both. The button in the top bar says where the campaign is and how much isn't on GitHub yet,
  and leads to a page about it. The first page says it for every campaign. Without a second place, clearing the browser's data loses the campaign, and that page says so.
  - A folder works only in Chrome and Edge on a computer, because other browsers don't let a page use one. It is written at once and read again when the GM comes back to the page. The browser may ask for permission again.
  - GitHub is only written when the GM chooses Sync, as on the PC.
- **Saving and syncing are two interfaces**, asked for by the GM on 2026-12-31. More places are planned: a cloud folder in the PC app, then OneDrive in the web app, and later a service of ours.
  - **Saving is `ICampaignStorage`** (`web/Saving/`): where the device keeps its campaigns for good. `BrowserStorage` is the only one. `Shelf` keeps the campaigns that are open, and hands it every change.
    The PC app writes to the campaigns folder directly, so it needs none.
  - **Syncing is `ISyncService`** (`web/Syncing/`), a kind of place, **and `ISyncPlace`** (`app/Syncing/`), one campaign in it. A new kind is those two and a card for the page "Where it is saved",
    registered in `Program.cs`. `Syncs` runs them all, and knows none by name. Each place has its own `SyncLink` with what both sides had the last time, so a campaign can have several.
  - A place never decides what happens when both sides changed something. If it needs the GM first, such as to sign in again, `Open` returns null. That isn't a failure, and it never opens a window unasked.
  - `app/Syncing/` is in both apps. The PC app doesn't use it yet: it syncs with Git, through `Modules/GitHub/`.
- **One set of rules brings two places together** (`app/Syncing/Exchange.cs`), for GitHub and for a folder. It compares both with what they had in common the last time, file by file. What only one side changed goes to the other.
  If both changed a file, nothing goes anywhere until the GM has chosen one, or both if the changes are apart. A choice only counts for the two versions that were shown.
  An emptied repository or folder never empties the device, and a campaign from a newer version is left alone.
- **A sync is one commit on top of the newest one** (`GitHubPlace.cs`), made through GitHub's own interface. It is never forced. If somebody else was first, it looks again.
- **The example becomes a copy of the GM's own**, so nothing is ever sent to the example's repository.
- **A copy is the same zip as on the PC**, without the history.
- **Its addresses start with `/app`**, which is `Address.Root`. Use `Urls` for links, so they work in both apps. An address inside a campaign only opens on a device that has the app already.
- A new version downloads by itself, but a page that is open goes on with the old one until the GM chooses the new one or closes the app.
- The browser may refuse to keep things, as in a private window. On an iPhone the icon on the home screen has its own storage, apart from Safari.
- **To run it:** `dotnet run --project web -- --pathbase=/app`, and open localhost:5212/app/. Working without internet only works once it is published.

- **It is compiled ahead of time for the site**, in `site.yml` only, because that takes 4 minutes. Together with reading less, that brought a made-up campaign of 668 files from 10 seconds to 2.4, on a
  processor slowed down 4 times. Its first page then takes 1 second, and the links are known after that. The price is a first download of 12 MB instead of 4.5.
  Delete `web/obj` when changing between the two kinds of build, or the app stops as it starts.
- **A GM's own campaigns** come from the same GitHub App as on the PC, with the same code (`GitHubAccount.cs`). The sign-in is kept in the browser's storage, so `index.html` allows no script from anywhere else.
  Without `GitHub:SignIn` in `web/wwwroot/appsettings.json`, nothing about connecting GitHub is shown. That address also has to be in the `connect-src` of `index.html`.
- `Saved` isn't worked out while a campaign is read in a browser, because that takes as long as reading it. `Save` works it out from `Seen` for the pages that change.

### The sign-in service

GitHub's sign-in doesn't answer a web page of another site. The GM decided on 2026-12-29 to run a small service for it, instead of having every GM make a key at GitHub. It is `signin/worker.js`, for Cloudflare's free plan.

- It passes on three questions: a new code, whether the code was entered, and the renewal every eight hours. It refuses everything else, and other sites. Campaigns never go through it.
- **It has no secret and keeps nothing**, also no log. The GM enters a code on GitHub, as on the PC. A sign-in without a code would need the GitHub App's secret in the service, and somebody to look after it.
- Its address is in `web/wwwroot/appsettings.json`, and in the rules of `web/wwwroot/index.html` about what the page may reach. Without the first, nothing about connecting GitHub is shown.
- While it is down, signing in and renewing don't work. Campaigns on the device still open.
- Cloudflare takes it from this repository, folder `signin`, and updates it with each change on `main`. Test it with `node --test signin/worker.test.mjs`.

Still to come: an AI through OpenRouter, handouts, the history of a campaign, what a player sees, and syncing at the table with a GM who has no PC.

## Players

Asked for by the GM on 2026-12-29, for an in-person session: players take notes, and the GM sends them handouts. It is a module, `app/Modules/Players/`, and a page for phones, `site/play/`.

- **There are two ways, and both use the same page.** Neither needs internet at the table, an account or a service of ours.
  - **Without a connection:** the player opened campaignloom.net/play once before, and it keeps itself on the phone. **Show to players** on an entry shows a code to scan. Notes are shared through the
    group's own chat, and the GM pastes them on the page Players.
  - **On the same Wi-Fi or hotspot:** the GM chooses **Let phones connect**. Phones open the page from the PC, handouts arrive by themselves, and notes come straight back.
- **The second way can fail for reasons the app can't mend**, such as a phone's VPN, Windows Firewall, or Wi-Fi that keeps devices apart. So the first always has to work alone.
- **Players only get words, plain formatting and pictures** (`Handout.cs`). Only the names of the tags are kept, so where a link leads, comments and what was taken over never leave the PC. The GM sees exactly what they
  get, and can change the name or leave something out just for them. The entry itself stays the same. Showing something doesn't mark it as known, because the GM may show it to one player. There is a button for that.
- **A small handout is a link in a still code.** What is after the `#` isn't sent to the site. A bigger one is a code that keeps moving, about 3.5 KB a second, so pictures are shrunk to about 45 KB. Any codes will do, in any
  order, a few more than there are pieces. The format is in `codes.js`, which is in the app and the page: a test compares them.
- **The page trusts nothing it is given**, because anyone can make a link. It builds the text anew from a list of tags, and may only run its own files.
- **The page from the PC is a server of its own** (`TableServer.cs`, port 5213), on only while the GM wants it. It has the page, the handouts that were sent and a place for notes, so nothing else of the app is on the network. The
  address has a key. It isn't encrypted, so somebody on the same open Wi-Fi could read along.
- A browser gives such a page no camera and no way to open without the PC, and what it keeps belongs to that address. So **Take them along** moves a player's handouts and notes to campaignloom.net/play.
- **A player's notes are what that player thinks**, and never canon. They become an entry of the session's journal, from the table and without a status. Links and HTML in them stay plain words.
  The phone calls them sent only once they are in the campaign's files.
- **A photo is a note of its own and saved at once**, because a phone can close the page while the camera is open. It is made smaller first, to 1800 pixels. The GM can also add photos on the page Players, such as ones from the chat.
- **Phones get a new version of the page by themselves**, asked for by the GM on 2026-12-31. `site.yml` puts a number made from all files in `site/play/` in `sw.js`, and a phone that sees another number gets the page again
  the next time it opens with internet. The time after that, it shows the new one. Handouts and notes are kept apart from that, so they stay.
- `PlayersPort` in the settings chooses another port.

- **It is a `Trial`, so it is off until the GM turns on Players under Features.** Decided by the GM on 2026-12-31: 0.3.0 includes it like that. What changes in it later comes in previews of 0.4, and 0.3.x only
  mends what is already released. Reading photos belongs to the same switch. Turning it off also stops the page for phones.

Still to come: a GM who runs the game from a phone, and what only one player gets.

## Trying things out

The example campaign, *The Empty Ferry*, is for showing the app and for testing it. It has a repository of its own,
Lightheart54/campaign-loom-example, and nothing in it comes from a real campaign. Clone it into `library/campaign-loom-example`.

- **By hand:** `dotnet run --project app --launch-profile example` starts the app at localhost:5211 on a throwaway copy, beside
  the real one at 5210. The copy sits in a temporary library, so the real campaigns and the saved colors are out of reach. It has
  no Git history, so it can't be synced. Every start makes a new copy, and stopping the app with Ctrl+C deletes it.
- **At a certain point:** the profiles `example-planning`, `example-table` and `example-debrief` start with the newest session there, with something to do. They set
  `TryAt`, which works only on a throwaway copy. `example-core` starts with every module off.
- **Any other campaign:** set `TryCopyOf` to its folder, such as `../library/my-campaign`. It is only read.
- **In tests:** `new Throwaway(folder)` makes the same kind of copy. Mark a test that needs the example with `[ExampleFact]`. It is
  skipped, with the reason, if the example isn't there. `CAMPAIGN_LOOM_EXAMPLE` can name another folder.
- The example has at least one of everything the app keeps track of, and `tests/ExampleTests.cs` checks that. When the file format
  gets something new, add it to the example too.
- If the app is running and the code has changed, stop it before starting the example, because it locks the built files.

## First version

- Campaign files, with a session that knows which of the six steps it is on
- Skill instructions for each step
- Web app: thread board, prep screen, table log, debrief checklist
- GM brief and player recap

Build order: 6, then 1 to 3, then 4 and 5. The debrief comes first because thread suggestions are
only as good as the facts behind them. Debriefing a session that was already played also fills the
campaign with real data for step 1.

Later: Homebrewery export, then built-in AI.

## Importing the existing campaigns

Old chats don't reliably show what was played. Imported facts therefore start as `prepped` or
`idea`, with a source link, and become canon only when the GM confirms them. Session recaps are
the best source, but they mix what was played with Claude's own suggestions, so they need the
same check.

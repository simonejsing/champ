# Champ — game plan

A top-down night-time lane game. The hero leaves the castle, clears monster camps along four lanes,
and unlocks waves of minions that march out to neutral objectives to gather resources. Resources buy
upgrades in the castle; the end goal is to grow strong enough to beat the boss hidden in the wilds.

The plan is built as small playable steps. Each one ends with a build to play and a short
checklist; feedback comes from playing, not from reviewing code.

## Design

### Map
- About 260×260 with the castle in the middle and a gate on each side.
- Each gate leads down a lane to one neutral objective near the map edge.
- The open ground between lanes is the **wilds**, home to rarer resources, tougher monsters and the boss.

| Lane | Objective | Resource | Notes |
|---|---|---|---|
| West | Forest | Wood | Easiest lane, the obvious first target |
| East | Quarry | Stone | |
| South | Iron Mine | Iron | |
| North | Gold Mine | Gold | Hardest lane |
| Wilds | Scattered spots | Moonstone, Ghostcap | Rare; guarded by tougher monsters |

Upgrades are priced in the order the lanes open: wood alone buys the first steps (the hero's
sword and armour, faster mining), wood and stone the next, and iron and gold the later levels.
The rare resources pay for formations and top-tier upgrades.

### Monsters
Monsters get stronger the further they are from the castle.

- **Gloomwolf** (tier 1): fast, weak, comes in packs.
- **Bristleboar** (tier 2): charges at you.
- **Mossback Troll** (tier 3): slow and hits hard. Lives in the wilds.
- **Boss, "The Gloam":** a huge shadow beast that can put out light bearers, so extra lights matter.

Each lane has two camps: a tier-1 camp halfway along and a tier-2 camp at the objective. Monsters
attack the hero and minions within a limited range, then return to their lair.

Every camp has a **lair**. A cleared camp respawns after a countdown for as long as its lair
stands. Destroying the lair (lots of HP) removes the camp for good.

### Minions
- Waves start small and weak and walk their lane to the objective.
- **Waves are timed, plus a bonus wave each time a camp on that lane is cleared.**
- Minions lose HP slowly and gather until they expire. Resources reach the stockpile as they are
  gathered. Healthier minions live longer and so gather more.
- One minion per wave carries a **light**. If the bearer dies, the wave is lost in the dark and the
  rest die too.
- Waves march in a line at first; other formations can be researched later.
- Castle upgrades (weapons, armour, extra lights, faster mining, bigger waves) only apply to waves
  sent after the purchase.

### Hero
- Moves with WASD or the arrow keys.
- **Attacks with Space, hitting every enemy within a short radius.**
- Gathers by holding **E** inside an objective clearing, but only once **every monster camp on
  that objective's lane is defeated**. Until then the objective is marked "(guarded)" and standing
  in it names the camp in the way.
- Recalls to the castle with **B** (a 2-second channel that moving cancels).
- Respawns at the castle after dying. No lose condition; killing the boss wins.

### Decisions made
| Question | Decision |
|---|---|
| What unlocks a lane? | **The hero discovering the objective**: walking into its clearing, but only once its lane is open and its **halfway camp has been beaten at least once**. Reaching it before that does not count; the clearing says to beat the den and come back. A den that respawns later does not undo a discovery. |
| How does the hero attack? | **A key (Space) with a short-radius hit around the hero.** |
| What spawns waves? | Timed waves plus a bonus wave per camp cleared on that lane (default, open to change). |
| In what order are lanes taken? | **Forest → Quarry → Iron Mine → Gold Mine.** Each lane opens once every camp on the lane before it is cleared, and stays open. Monsters on a locked lane are warded: blue, immune to the hero's blows, still dangerous. (The wilds are open ground, so a barred gate alone could be walked round.) |
| When can the hero gather at an objective? | **Only once every camp on its lane is defeated.** |
| Does a respawned camp lock its objective again? | **Yes**: while any camp on a lane stands, its objective is guarded. Lane order stays latched: a lane once open stays open. |
| How do resources get home? | Credited instantly as gathered (default; hauling back is a possible later step). |

## Steps

Status: ✅ done · 🔶 built, awaiting playtest · ⬜ not started

### Groundwork
1. ✅ **Bigger map with four lanes.** Four gates, four paths, objective clearings with scenery,
   torches along lanes, edge labels pointing to each objective.
   Extras added from feedback: solid scenery, low props with short shadows, recall on **B**,
   **Esc** to quit.
2. ✅ **Gathering and HUD.** Hold **E** in a clearing to gather (1 per second); resource counts
   along the top; floating "+1" text. Debug keys: **F1** adds 100 of everything, **F4** speeds the
   game up 2x/4x/8x/16x then back to 1x, **F3** returns to normal speed. (Invulnerability arrives with combat in step 3.)

### Combat
3. ✅ **Hero combat and one wolf camp on the west lane.** Space swings at everything within a
   short radius (hold to keep swinging). Three Gloomwolves halfway down the west lane notice the
   hero within 7 m, or when one is hit, and attack as a pack; chased more than 16 m from their den
   they go home and heal. The hero has 100 HP, heals inside the keep, and on death gets up at the
   castle after 5 seconds. Health bars, damage numbers, hit flashes. Debug: **F2** invulnerable.
   Added from feedback: an objective cannot be gathered until the camps on its lane are defeated.
4. ✅ **All camps, monster types scaled by distance.** Every lane has a wolf den 60 m out and a
   guard camp on the objective itself. The guard camps bring the tier-2 **Bristleboar**: slow and
   tough, and it charges, planting itself and showing its line as a red strip on the ground
   before running it; step off the line and it stands spent for a moment. Lanes harden by pack
   size, Forest → Quarry → Iron Mine → Gold Mine. A fresh hero can clear the Forest; the Quarry
   is a stretch; the Iron and Gold Mines need upgrades (step 11) or F2. A guarded clearing names
   every camp still standing on its lane.
   Added from feedback: lanes must be taken in order, starting with the Forest. Monsters on a
   locked lane are warded (blue, "Immune"), locked objectives are labelled "(locked)", and a locked
   clearing says which lane to clear first.
5. ✅ **Lairs and respawning.** Every camp has a lair, a solid stone mound beside the den or
   behind the guard camp (400 HP for dens, 700 for guards). A cleared camp shows "Back in Ns" over
   its lair and returns whole at its posts after 45 s (dens) or 60 s (guards), guarding its
   objective again. Striking a lair calls its camp; razing it leaves rubble and the camp never
   returns. Lairs on locked lanes are warded. Minimap bottom-right: lanes, objectives (dim while
   locked), camps (red standing, blue warded, grey respawning, gone once razed) and the hero.

### Minions
6. ✅ **Lane unlock and first waves.** Walking into an open lane's objective discovers it (an
   announcement says so). From then a wave of 3 minions sets out every 30 s, the first at once,
   from just outside that lane's gate, walking the lane in single file to the objective, where
   they spread round the clearing and gather (about 1 resource per 4 s each, straight into the
   stockpile, with "+1" over them). They lose health steadily and live about a minute, so the
   longer they survive after arriving, the more they bring in. Like the hero, they gather nothing
   while a camp on the lane stands. Minions and monsters ignore each other for now. HUD shows the
   next wave per discovered lane; minions show on the minimap.
   Added from feedback: a green health bar over every minion's head, and a marker at each
   discovered lane's spawn point with a "Next wave Ns" countdown over it.
7. ✅ **Minions fight.** Monsters notice minions as they notice the hero (within 7 m, the
   whole camp together) and go for whichever target is nearest, hero or minion; boars charge
   minions too. A minion fights any monster within 4 m (4 damage a second), then returns to the
   lane or its spot and carries on. A fresh wave of 3 wears a wolf down but cannot beat a full den
   alone, so standing camps chew through waves unless the hero helps; kills by minions clear a
   camp like the hero's. Minions flash red when hit; their blows show pale blue, blows they take
   orange.
   Added from feedback: a camp beaten back but not wiped out resets whole. Once every survivor
   has given up the chase and is home again, its fallen come back at their posts too.
8. ✅ **Light bearer.** One minion per wave, in the middle of the file, carries a lantern (its own
   sprite, a real warm light, a yellow minimap dot). If every bearer in a wave dies, the rest are
   lost in the dark: they stop where they stand, gather nothing, and fade away within 1.5 s under
   "Lost in the dark". Losing anyone else does not lose the wave. Bearers per wave is a setting
   (`Balance.WaveBearers`, 1 for now), ready for the extra-lights upgrade.
   Added from feedback: an objective is only discovered (and its waves only start) if the hero
   reaches it after beating its lane's halfway camp at least once.
9. ✅ **Secured lanes send bigger waves** (replaces the original "bonus wave on each camp
   cleared", at the user's request). Once both lairs on a lane are razed, the lane is secured for
   good: every wave sent down it from then on has 6 minions instead of 3, still with one light
   bearer in the middle. Razing one lair is not enough; waves already out keep their size. An
   announcement says so, and the objective's label reads "(secured)" in green.

### Castle economy
10. ✅ **Upgrade menu in the throne room: weapons and armour.** A throne stands at the back of
    the throne room (north of the dais), solid, with a torch either side. Standing within 1.5 m of
    it shows "Press E for upgrades"; E opens the menu, Esc or E closes it (Esc no longer quits
    while it is open), and walking away closes it.
    Buy with **1** / **2** or the Buy buttons; the hero stands still while it is open. Each goes
    to level 3. Weapons: minion blows 4 → 6 → 8 → 10. Armour: minions take 80% → 65% → 50% of
    every blow. Level n costs 25n Iron plus 30n Wood (weapons) or 30n Stone (armour). Each wave
    keeps the levels it set out with, so only waves sent after a purchase carry it, and they show
    it: weapons turn the pick into a sword (steel, then a red crossguard and longer blade, then
    gold-hilted); armour swaps the cap for a helmet, then adds pauldrons and a breastplate, then
    full plate with a red plume. Bearers keep their lantern but show the armour.
11. ✅ **More upgrades** in the same throne menu, now split into two tabs, **Minions** and
    **Hero**, switched with **Tab** or by clicking a heading; the number keys (or the Buy buttons)
    buy within the open tab:
    - **Faster mining** (3 levels, 30n Wood + 20n Stone): each minion gathers 0.25 → 0.33 →
      0.42 → 0.5 a second.
    - **Extra lights** (2 levels, 30n Gold + 20n Wood): 2, then 3 light bearers a wave, spread
      evenly down the file. The wave is lost only when every one of them is dead.
    - **Bigger waves** (3 levels, 25n Gold + 25n Stone): +1 minion a wave per level, on top of
      either size (3, or 6 once the lane is secured).
    - **Hero sword** (3 levels, 20n Iron + 20n Wood): swing 20 → 26 → 32 → 38, at once.
    - **Hero armour** (3 levels, 20n Iron + 20n Stone): the hero takes 85% → 70% → 55% of every
      blow, at once.
    Like weapons and armour, the three minion upgrades reach only waves sent after the purchase.
    Added from feedback: the upgrade menu is split into tabs so it is not squished, and the
    markers pointing the way to each objective are icons of its resource (log, boulder, ingot,
    nugget) instead of names, framed in the lane's state colour (blue locked, red guarded, green
    secured) with the distance under them off screen. The stockpile counts use the same icons.
12. ✅ **Formations.** A third tab in the throne menu, **Formations**. Line is known from the
    start; Wedge (40 Gold + 40 Iron) and Ring (60 Gold + 40 Iron) are researched once each, then
    chosen with the same key or button. Researching does not choose; only waves sent after choosing
    march in the new shape. Bearers take the sheltered places, and every shape stays inside the
    lane's width.
    - **Line:** single file, bearers in the middle (as before).
    - **Wedge:** a V, its tip leading, the bearers down the middle inside it. Its minions hit 25%
      harder.
    - **Ring:** the rest in a circle, the bearers side by side in its middle. The bearers take half
      of every blow.
    The design pays for formations with the wilds' rare resources; gold and iron stand in until
    those arrive in step 13 (`Balance.FormationCost`).

### Wilds and boss
13. ✅ **Rare resources in the wilds.** Four clearings off every lane, one in each quarter of
    the wilds on the diagonal (72 m out each way): two **moonglades** in the north yielding
    **Moonstone** (blue-grey turf, pale crystals, a cold blue glow) and two **mires** in the south
    yielding **Ghostcap** (black bog, pale mushrooms, a sickly green glow). Each is ringed by its
    own props with a gap on every side, and guarded by a camp of the tier-3 **Mossback Troll**
    (320 HP, 24-damage club blows every 2 s, slower than the hero but with a reach that matches
    his swing): two trolls on a moonglade, a troll and two wolves on a mire. Troll camps are never
    warded, have a lair (900 HP) and come back 90 s after being beaten while it stands. Only the
    hero gathers there (no lane, so no minions): hold **E** in a beaten spot for 1 every 2.5 s. A
    badge with the resource's icon shows over a spot on screen (red frame while its trolls stand),
    but is not pinned to the screen edge: the wilds are for exploring; the minimap shows all four.
    Rare resources now pay for **formations** (Wedge 25 Moonstone + 30 Gold, Ring 25 Ghostcap + 30
    Gold) and the **top level of every upgrade** (+15 Moonstone for minion weapons, hero sword and
    bigger waves; +15 Ghostcap for the rest). The stockpile bar shows icon and count only, to fit
    six resources.
    A fresh hero cannot beat a troll alone; a couple of levels of hero sword and armour should do
    it, or hit-and-run, since it is slower.
14. ✅ **The boss.** The Gloam waits in a ruined arena in the far north-east corner of the wilds,
    past the north-east moonglade: a broken ring of stone 14 m across with a wide gap facing the
    keep, four broken pillars inside, cracked dark flagstones and four braziers. The minimap shows
    the arena (and the Gloam) once the hero has come near it. It wakes when the hero steps inside
    the ring or strikes it. 2400 HP, slower than the hero; a big purple health bar shows under the
    stockpile while it fights. Leave the arena (or die) and it goes back to the middle and heals in
    full: it has to be beaten in one go. Slain, it stays dead ("The Gloam is slain!"; the victory
    screen is step 16). Every attack is telegraphed:
    - **Slam** when the hero is close: a red disc round it firms up for 1 s, then 30 damage to
      everything inside (minions too). Step out.
    - **Lunge** at middle distance (its opening move): its line shows as a red strip for 0.9 s,
      then it runs 13 m along it for 35 damage, and stands spent for a second. Step off the line;
      the pillars stop it.
    - **Snuff** every 14 s (first at 6 s): a violet ring closes in on it over 1.6 s, its full reach
      (10 m) marked faintly. Then every light inside goes out: the braziers for 15 s, the hero's own
      light for 5 s, and light bearers' lanterns for good. A wave whose lanterns are all out is lost
      in the dark, as if its bearers had died, which is what extra lights are for once waves come
      to the fight (step 15).
    Below 40% health it is enraged: wind-ups and cooldowns shrink to 70%.
15. ✅ **Rally.** While the Gloam fights, every wave that still has a light drops its work and
    marches to the arena ("Every wave rallies to the Gloam's arena"), and new waves go straight
    there from the gate. They leave by their own lane, turn off it into the wilds, go round the
    north-east moonglade (over its top or round its east side, whichever is nearer) to the gate
    and in. Called to arms, rallied minions stop wearing down, so even the far lanes arrive whole.
    Inside, lit lanterns take posts round the ring's inner edge, a wave's bearers spread evenly
    (two or three are always further apart than one snuff can reach); everyone else falls on the
    Gloam, with their wave's weapons and formation. Its slam and lunge hurt them as they hurt the
    hero, and a snuff that reaches a post puts that lantern out for good: keep the fight away
    from your lights. When the fight ends (slain, or reset because the hero left) the waves walk
    back the way they came, onto their lanes, and work again ("The waves go back to work").
16. ✅ **Victory screen and restart.** Three seconds after the Gloam falls (its toast, the
    braziers coming back), the world holds still under a deep blue veil: **Victory** -- "The Gloam
    is slain, and the night lifts from the wilds" -- and how the game went: time taken, waves and
    minions sent, lanes secured, lairs razed, upgrades bought, times the hero fell, and everything
    gathered (icon and count, spending not taken off). **R** (or Enter, or the button) plays again
    from scratch by reloading the scene; **Esc** quits. Debug **F5** slays the Gloam on the spot,
    to reach the screen quickly.

### Polish
17. ✅ **Art pass:** pixel sprites, damage numbers, sound.
    - **Props** are drawn now, not plain boxes: tree crowns, boulders, rusty iron seams, gold
      nuggets, moonstone crystals and ghostcap mushrooms (16x16, two looks each, seen from above),
      on lit quads that sit in the torchlight and cast shadows the shape of the drawing.
    - **Torches and braziers** burn with a drawn flame that flickers, the light breathing with it.
    - **Damage numbers** pop in big and settle; bigger blows print bigger, minions' smaller.
    - **Sound**, all synthesised at start-up (`SoundSynth` in the sim, no audio files): swings,
      blows by weight, warded clinks, the hero hurt and falling, recall, monster deaths, lairs
      crumbling, gathering by resource (chop, pick, crystal chime, bog squelch) and minions'
      faint patter, a horn as each wave sets out, the throne menu, upgrades and refusals,
      announcements, and the Gloam's voice: a roar as it wakes, a rumble rising into each slam,
      a growl and rush for the lunge, the dark drawing in for the snuff (timed to end as the
      lights go out), its death and a fanfare for victory. A night ambience loops throughout;
      a low drone and heartbeat swell in while the Gloam fights. Sounds fade with distance from
      the hero. **M** mutes.
18. ✅ **Balance passes** from playtests. Gameplay numbers live in `src/Champ.Sim/Balance.cs`.
    - **Pacing report:** `dotnet run -c Release --project tools/Champ.Pacing` plays the sim headless
      (about ten minutes) and prints what each lane earns a minute, stand-and-swing fights with every
      kind of camp at each upgrade level, lair razing times, what the whole upgrade tree costs in
      minutes of income, and how the Gloam fight runs alone, with the rally, and both. Read it beside
      playtest notes; rerun it after changing `Balance.cs`.
    - **First pass**, from the report:
      - **Lane camps come back after 3 minutes** (were 45 and 60 s). Before, nearly every wave
        walked into a returned camp, so a lane earned nothing until both its lairs were razed.
      - **Upgrades cost more, and each level steeper:** level 1 is some 2.5x what it was, and
        levels 2 and 3 cost 2.5x and 5x level 1. The whole tree used to be about five minutes of
        one secured lane's income.
      - **Lanes harden from Forest to Gold:** monsters on the Quarry, Iron Mine and Gold Mine lanes
        have 1.2x, 1.45x and 1.75x the health and damage (charges included). Standing still, a
        hero with no upgrades cleared the Gold Mine's guard in 4 s.
      - **Trolls ease off** (280 health, was 320; 18 a blow, was 24): they killed a standing hero
        until sword and armour were at level 3.
      - **Rallied minions hit the Gloam twice as hard.** Every wave together, unupgraded, did
        about 4 damage a second, so bringing them barely mattered.
    - **Second pass: a ten-minute game.** The pacing report now opens with a bot that plays a
      whole game in the sim (`dotnet run -c Release --project tools/Champ.Pacing -- game` runs just
      that): lanes in order, home to the throne after each to heal and buy, the wilds for rare
      resources, then the Gloam. It walks at the hero's speed, sidesteps boar charges and the
      Gloam's slams and lunges, and falls back home when badly hurt. It started at well over half
      an hour, stuck at camps it could not beat without an upgrade it could not yet afford. It now
      wins in about 8 minutes; a person exploring and reading the menus should take about 10.
      - **Upgrades follow the lanes:** each level has its own price in what the lanes yield in the
        order they open. The first level of the hero's sword and armour and of faster mining costs
        wood alone; minion weapons, armour and bigger waves start at wood and stone, as do the
        second levels of sword, armour and mining; only later levels need iron and gold.
      - **Lanes harden less:** 1.15x, 1.3x and 1.5x past the Forest (were 1.2x, 1.45x and 1.75x).
      - **Lairs fall faster:** wolf dens 250 health (were 400), guards 450 (700), wild camps 600
        (900).
      - **Less rare resource:** 10 for each top level (was 15), 15 to research a formation (25).
      - **The Gloam** has 2000 health (was 2400).

### Menus and clarity
19. ⬜ **Pause menu and settings.** **Esc** opens a pause menu instead of quitting outright (one
    stray press currently ends the game): Resume, Controls, Settings and Quit, with the world held
    still behind it. Settings: effects and music volume as separate sliders, fullscreen or window,
    and the controls hint shown or hidden. All remembered between runs. The throne menu's Esc still
    just closes the throne menu.
20. ⬜ **Clearer upgrade effects.** The throne menu says each effect in plain terms: faster mining
    as a minute's gathering per minion (15, 20, 25, 30) rather than "0.25 a second", armour as
    "takes 80% of each blow". A note under the minion tab says upgrades reach only waves sent from
    now on, and the "Next wave" line shows a small mark once the next wave will carry a new upgrade.
21. ⬜ **First-game guidance.** Short prompts driven by what the player has done so far: move, beat
    the West Wolf Den, walk into the Forest, visit the throne, raze a lair. Each one goes once its
    step is done and never comes back. All of them can be switched off in Settings, and they are
    skipped after the first game.

### Longer games
22. ⬜ **Save and continue.** The game saves when you quit and every minute: the sim's whole state
    (stockpile, upgrades, camps, lairs, waves in the field, the Gloam). A title screen offers
    Continue and New game. Saving is plain C# in the sim, so tests round-trip a world mid-fight and
    check it plays on identically.
23. ⬜ **Difficulty levels.** Easy, Normal and Hard, chosen on the title screen, scaling a few
    `Balance.cs` numbers together: lane toughness, upgrade prices, respawn times and the Gloam's
    health. The pacing report prints a column for each level.
24. ⬜ **Raids on the keep.** Now and then a pack sets out from a standing camp and marches up its
    lane to the keep, with an announcement and a marker on the map. Raiders attack waves they meet
    on the way, and if they reach the gate they damage the stockpile. This gives the hero a reason
    to come home and gives razing lairs a second payoff.
25. ⬜ **Decide on hauling.** The plan's open question: should minions carry what they gather back
    to the keep instead of it being credited at once? Hauling makes long lanes cost something and
    lets raiders ambush loaded waves, but it slows the economy and needs rebalancing. Try it behind
    a debug switch, measure it with the pacing report, play it, then keep it or drop it.

## Testing
- Logic tests: `dotnet test tests/Champ.Sim.Tests` (no Unity needed).
- Pacing: `dotnet run -c Release --project tools/Champ.Pacing` (see step 18).
- Rendering: run the built `Champ.exe -benchmark` (add `-screen-fullscreen 0 -screen-width 1920
  -screen-height 1080` for a fixed size). It measures frame times in the keep, where most torches are
  in view, and at the Forest, writes `benchmark.txt` beside the exe and quits. Note that the player
  saves the window mode it ran in.
- Builds: headless batchmode needs a licence this machine lacks; launching the editor windowed
  with `-quit -executeMethod Champ.Unity.Editor.BuildScript.BuildWindowsCli` builds with the
  signed-in licence.

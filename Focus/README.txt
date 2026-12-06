GUNPLAY for GTA IV (Complete Edition 1.2.0.59, ScriptHookDotNet)
==================================================================

INSTALL
  1. Copy the folders in this archive into your GTA IV folder (the one with GTAIV.exe), keeping the folders:
       scripts\Gunplay.cs, scripts\Gunplay.ini   -> GTAIV\scripts
       update\pc\textures\gunplay.wtd, hud.wtd   -> GTAIV\update\pc\textures
       GunplayMirror.asi                         -> GTAIV (next to GTAIV.exe)
  2. Requirements:
       - GTA IV The Complete Edition 1.2.0.59 (Steam)
       - FusionFix (it loads the update folder) with its ASI loader (Ultimate ASI Loader, dinput8.dll)
       - ScriptHookDotNet for the Complete Edition (with ScriptHook.dll and aCompleteEditionHook.asi): the public
         1.7.1.8 or 1.7.1.9
       - Optional, for the shoulder swap: Proper Cover and Drive-By (it moves the camera to the other shoulder;
         GunplayMirror.asi then makes Niko change hands). GunplayMirror.asi works on 1.2.0.59 only.
  3. hud.wtd replaces the game's HUD texture file through FusionFix's update folder. It is the game's own HUD
     textures with only the old aiming reticle blanked, so it conflicts with other mods that replace hud.wtd
     (HUD texture mods): keep only one.
  Tested on 1.2.0.59 with FusionFix, ScriptHookDotNet 1.7.1.8 and 1.7.1.9, and the GTA IV RTX (Remix) setup.

TROUBLESHOOTING
  - No reticle, no wheel pictures, no bars at all (but Focus still slows time): the game could not load gunplay.wtd.
    Gunplay says so on screen once ("its pictures (gunplay.wtd) did not load"). Check that FusionFix is installed and
    loading (its update folder is what reads update\pc\textures). With ReShade or ENB, try once without it: a
    player found that it caused this on their setup.
  - Nothing at all (no Focus, no wheel): ScriptHookDotNet is not loading scripts. Open ScriptHookDotNet.log in the
    GTA IV folder and look at what it says about Gunplay. "'GTA.Ped' does not contain a definition for
    'MemoryAddress'" there means Gunplay 1.3 or older with the public ScriptHookDotNet 1.7.1.8: update to 1.4.
  - Controller does nothing (no reticle when aiming, no Focus, no wheel): before 1.4 only the first controller slot was
    read; 1.4 reads all four.
  - Switching episodes (new game / load from the pause menu) inside one session: Gunplay starts fresh in the new
    episode by itself since 1.3.

Choose your features
  Every part can be switched on or off on its own: the list is at the top of scripts\Gunplay.ini (1 = on, 0 = off),
  with what turning it off gives back and ready-made mixes (for example just the aim camera and the kill camera).
  Reticle = 0 removes Gunplay's reticles; the game's own ring is blanked by update\pc\textures\hud.wtd, so delete
  that file too if you want the game's ring back.

What it changes
  - Aim camera: over the shoulder, a little back from the game's own (Niko from the waist up, left of centre),
    closer with a rifle at the shoulder and closest in Focus. Your own aim zoom (mouse wheel / right-stick click) is kept, in Focus too,
    and the picture stays steady while you fire (a small per-shot camera kick is available as ShotKick = 1 in the ini). It only ever moves along the game's own aim line, so
    the middle of the screen is exactly where the shot goes. It backs away only under open sky; indoors and against
    buildings it stays where the game puts it.
  - Reticles (the game's ring is hidden), each with its own behaviour:
      handguns  three dashes (left, right, below): wide and faint as the gun comes up, thrown open by every shot,
                wider on the move, tighter crouched
      SMGs      the same with a centre dot; the gap stays open through a burst. From a vehicle the same reticle
                shows while the drive-by aim button (or fire) is held, a little above the middle of the screen:
                that is where the game sends drive-by shots
      rifles    a dot; over a person a ring drops in around it and closes tight; automatic fire pushes the ring out
      shotguns  two arcs, thrown apart by the shot and drifting back
    A small dot shows while a gun is out but not aimed (IdleDot = 0 turns it off). ReticleScale in Gunplay.ini sizes
    the reticles and the hit ticks (0.8 = a fifth smaller). When the game hides its own
    HUD (the HUD setting, scripted scenes with the black borders) the reticle, the dot and the hit ticks go too.
  - Controller: free aim. The game's lock-on sends the shot to its own lock point instead of the reticle, so it
    is switched off (LockOn = 1 in Gunplay.ini brings it back).
  - Focus (hold Aim, press Caps Lock / click the right stick): time slows, the picture darkens, and the
    people you could shoot show their vitals - red on the head and heart (lethal), yellow on hands and legs
    (disabling). A yellow bar under the health bar drains while it is on (faster with every shot) and refills by
    itself and with every kill.
  - Vital shots (in Focus): head / heart = dead at once, arm = drops the weapon, leg = goes down.
  - Hit ticks at the reticle: white = hit, yellow = put down alive, red = killed.
  - Kill camera: a short slow-motion cut to the victim on the kill that ends a fight; in the middle of a fight
    only now and then (KillCamChance, KillCamCooldown in Gunplay.ini).
  - Shoulder swap (LB tap / E while aiming - the camera move is ProperCoverandDrive-By's): with GunplayMirror.asi
    in the game folder Niko really changes sides. While the camera is over his left shoulder the picture of him,
    of the gun in his hand and of his hat / glasses is mirrored: gun in the left hand, stance mirrored, and back
    when you swap back. Only the picture changes - the game still aims, fires and reloads as always, so shots
    land on the reticle. ShoulderMirror = 0 in Gunplay.ini (or deleting the .asi) gives the camera-only swap.
    Known limits: side-stepping while aiming left shows mirrored legs (they slide a little; mostly below the
    frame), and what the game starts at the real gun (muzzle flash, shells) stays there: the flash shows about a hand's
    width from the mirrored muzzle. Not mirrored in cover.
  - Weapon wheel (hold Tab / LB): eight slots, one per weapon class, with the game's own weapon pictures and
    "clip  reserve" under each gun. Point with the mouse or the right stick, release to take it. In The Lost and
    Damned and The Ballad of Gay Tony it shows those episodes' own weapons with their own pictures; a weapon it has no
    picture for (another mod's) shows its name instead.
    A short tap puts the weapon away / takes the last one out again.
    Picked while aiming (either shoulder), Niko lowers the gun for a moment and brings the new one up in its own
    proper hold (rifle at the shoulder with both hands); the camera holds still meanwhile.
  - ITEMS tab (Q / RB while the wheel is open): body armour and med kits you carry (2 of each, restocked when you
    save at a safehouse), headwear, eyewear and fingerless gloves on / off, flashlight on / off. Release on a slot to use it.
    Quick slots while the wheel is open: 1 = med kit, 2 = body armour.

Controls
  Keyboard / mouse : aim RMB, Focus Caps Lock (while aiming), wheel hold Tab (tap = holster), tabs Q, quick slots 1 / 2
  Controller       : aim LT, Focus right-stick click (while aiming), wheel hold LB (tap = holster, not while aiming),
                     pick with the right stick, tabs RB. Everything can be rebound in Gunplay.ini.

Files
  scripts\Gunplay.cs                    the script
  scripts\Gunplay.ini                   settings (optional)
  scripts\Gunplay.state                 what Niko carries (written by the script)
  update\pc\textures\gunplay.wtd        the mod's HUD art, plus the game's own weapon pictures re-packed for the wheel
  update\pc\textures\hud.wtd            the game's HUD textures with the old reticle ring blanked
  GunplayMirror.asi (game folder)       the shoulder mirror (1.2.0.59 only; on any other version it does nothing)

Simple Weapon and Radio Wheel (IV_Weapon_Wheel.asi)
  Both wheels open on Tab / LB. When that plugin is installed, Gunplay's wheel steps aside so that one works, and Gunplay
  says so the first time you press Tab / LB. To use Gunplay's wheel instead, set Wheel = 2 in Gunplay.ini and take
  that plugin out (IV_Weapon_Wheel.asi, .ini and its folder in plugins\). Its radio wheel goes with it (VI HUD has one).

Remove it
  Delete the files above. Nothing else in the game is touched.

The shoulder-swap camera, cover and weapon switching while aiming come from ProperCoverandDrive-By, which works
alongside it.

Changes
  1.4    Works with the public ScriptHookDotNet 1.7.1.8 too (it did not load at all there: "'GTA.Ped' does not contain
         a definition for 'MemoryAddress'"), the shoulder mirror included.
         The mouse wheel zooms in Focus.
         Controllers in any of the four slots work (only the first was read: a pad that Windows, Steam Input or
         DS4Windows put in another slot gave no reticle, Focus or wheel).
         With Simple Weapon and Radio Wheel installed, Gunplay's wheel steps aside instead of both opening on Tab / LB
         (Wheel = 2 keeps Gunplay's).
         VI HUD 1.0.3 is told that Gunplay draws the reticles, so it never adds its own dot on top.
  1.3    Switching episodes inside one session (pause menu > new game / load) no longer leaves Gunplay dead: it
         notices the new episode and starts fresh (new camera, its pictures loaded again).
         If its pictures (gunplay.wtd) cannot be loaded it keeps trying and says so on screen once, instead of a
         silent missing HUD; a TROUBLESHOOTING section in this README.
  1.2    No more camera jitter while firing (the game's aim zoom is kept; the shot kick is a setting, off by default).
         GLOVES on the ITEMS tab: Niko's fingerless gloves on / off.
  1.1    Feature switches: each part on / off in Gunplay.ini (new Items switch), listed at its top with examples.
         The wheel shows The Lost and Damned's and The Ballad of Gay Tony's weapons (no more white squares).
         A weapon picked on the wheel while aiming no longer leaves Niko holding it in the old gun's pose (a rifle
         held out one-handed like a pistol, on either shoulder); he now brings it up in its proper hold.
         On the left shoulder the mirrored gun now sits in his mirrored hands (it was drawn a few centimetres off,
         the support hand in front of a rifle's handguard): GunplayMirror.asi mirrors each gun about its own centre line.
  1.0    First release.

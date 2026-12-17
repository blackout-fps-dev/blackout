The squad voice set, generated in house, 2026-12-17.

Fifteen lines, English, one voice, the shouting/strained delivery picked from three takes on 2026-12-17.
Nothing here is third-party audio: no pack is credited for this folder because no pack is used in it. The
set documented here before (RADIO SOLDIER by VoiceBosch, CC BY-SA 4.0, plus three CC0 takes) is NOT
shipped any more: every file it had is replaced by name, or removed.

Every file is baked through the radio filter at generation time (low pass 3200 Hz, Q 0.7, then a soft
limit), mono OGG Vorbis 24 kHz, all at one loudness (about -18 dBFS RMS). The game's own radio filter
still runs on top at 5200 Hz, which removes almost nothing because nothing above 3.2 kHz survives the
first pass; the 0.05 distortion on top is the last bit of grit.

One file per slot, named after the slot, so a take lands in the right event with no code change:

  spot  direction  cover  grenade  behind  backup  openfire  reload  clear  down  secured
  man_down  right  left  throw

WHAT EACH ONE IS, and what it is not:
  spot       "Contact, front!"                 spotted an enemy
  direction  "He's flanking, watch the side!"  a contact whose side is not clear
  cover      "Taking cover!"                   taking a cover point
  grenade    "Grenade! Move!"                  a grenade coming AT the squad
  behind     "Behind you!"                     an enemy inside 12 m behind the player
  backup     "Moving to you!"                  moving to the player
  openfire   "Engaging!"                       opening fire after a quiet spell
  reload     "Reloading, cover me!"            changing a magazine
  clear      "Clear!"                          no enemy in contact for 6 s
  down       "Tango down!"                     one of THEIRS goes down, never one of ours
  secured    "Objective secured!"              the objective is taken
  man_down   "Man down!"                       a squadmate crosses the wound floor
  right      "On your right!"                  the contact is on the player's right
  left       "On your left!"                   the contact is on the player's left
  throw      "Fire in the hole!"               the PLAYER's own throw

  hurt is deliberately EMPTY. The code plays that slot when the PLAYER is hit, and a squadmate saying
  "I'm hit" for him reads as the wrong man being hit. The game's own hurt sound plays instead. If a short
  grunt is ever generated for it, drop it in as hurt.ogg and it is used.

Any slot with no file stays silent: with the set in the tree there is no fallback into the older
boy/girl folders, because a second voice inside the squad reads as a bug.

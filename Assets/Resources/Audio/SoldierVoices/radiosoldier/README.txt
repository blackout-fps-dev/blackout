The squad voice set: "RADIO SOLDIER" by VoiceBosch, 27 lines, CC BY-SA 4.0. Credit required, and the
credit is on the credits screen, in CREDITS_AUDIO.txt and in CREDITS.md.

One file per slot, named after the slot, so a take lands in the right event with no code change:

  spot  direction  cover  grenade  behind  hurt  backup  openfire  reload  clear  down  secured

DELIVERED (10 of the 27), all mono at matched loudness:
  spot       "Hostiles inbound"          1.85 s
  direction  "Enemy on the move"         1.39 s
  cover      "Secure the perimeter"      1.55 s
  behind     "Watch your six"            2.08 s
  backup     "Air support inbound"       1.58 s
  openfire   "Fire at will"              1.37 s
  reload     "Watch your ammo"           1.24 s
  clear      "Area clear"                1.42 s
  down       "Tango down"                1.52 s
  secured    "Objective secured"         1.66 s

NOT INSTALLED, on purpose. Two of the takes delivered do not say what their slot needs, and a slot that
plays the wrong line is worse than a silent one:
  - the take offered for "grenade" says "Artillery strike inbound". Nothing in the game calls artillery,
    and it is an incoming-ordnance warning, not a man shouting about a grenade at his feet. The grenade
    slot stays empty until a grenade line arrives, or until there is an artillery event to put it on.
  - the take offered for "hurt" says "We're under attack". That is a squad-wide alarm, not a man being
    hit, and the player's own hurt event must not play it. The hurt slot stays empty.

DOWN is an enemy report, not a squadmate report. "Tango down" plays when one of theirs goes down. There
is no man-down line in the set yet; when it arrives it goes in a slot of its own, because a squadmate
going down is a different call.

Any slot with no file falls back to the boy/girl folders, so the game never goes quiet waiting.

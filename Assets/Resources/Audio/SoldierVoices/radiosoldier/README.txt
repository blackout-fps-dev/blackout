The squad voice set: "RADIO SOLDIER" by VoiceBosch, 27 lines, CC BY-SA 4.0. Credit required, and the
credit is on the credits screen, in CREDITS_AUDIO.txt and in CREDITS.md.

Three of the files here are not from that pack: they are CC0 takes that fill the slots it has no line
for. They are listed below with their credits.

One file per slot, named after the slot, so a take lands in the right event with no code change:

  spot  direction  cover  grenade  behind  hurt  backup  openfire  reload  clear  down  secured  man_down

FROM THE SQUAD SET (10), mono at matched loudness:
  spot       "Hostiles inbound"          1.85 s
  direction  "Enemy on the move"         1.39 s
  cover      "Secure the perimeter"      1.55 s
  behind     "Watch your six"            2.08 s
  backup     "Air support inbound"       1.58 s
  openfire   "Fire at will"              1.37 s
  reload     "Watch your ammo"           1.24 s
  clear      "Area clear"                1.42 s
  down       "Tango down"                1.52 s   an ENEMY down, never one of ours
  secured    "Objective secured"         1.66 s

FROM THE CC0 TAKES (3):
  man_down   "I'm hit!"                  0.73 s   CC0, TyrantTim - a squadmate going down
  grenade    "Fire in the hole!"         1.17 s   CC0, qubodup  - the throw, not a warning
  hurt       "UGH"                       0.60 s   CC0, TyrantTim - the player being hit

WHAT EACH ONE IS WIRED TO, and what it is not:
  - man_down plays when a squadmate crosses the wound floor, once per fall. It is not a death: nobody on
    the player's side dies.
  - down ("Tango down") plays when one of theirs goes down. Do not use it for a squadmate.
  - grenade plays on the throw (ReleaseGrenade). It is not a warning that a grenade has landed near him.
  - hurt plays on the player being hit. There is no spoken pain line in any free pack, so it is the
    sound of being hit, not a word.
  - "Artillery strike inbound", delivered earlier for the grenade slot, is NOT installed: nothing in the
    game calls artillery, and it is an incoming-ordnance warning. If an artillery event ever exists, that
    is the line for it.

Any slot with no file stays silent: with the set in the tree there is no fallback into the older boy/girl
folders, because a second voice inside the squad reads as a bug.

Police radio takes, as background. The owner's own recordings, English, police dispatch.

Rules this pack lives by, from the user's own decisions:
  - it is background radio, never a squad bark: RadioChatter plays it at 0.11 against barks at 1.0,
    filtered (low pass 1900 Hz, high pass 420 Hz) and from a point 16-34 m away, never at the player;
  - every voice in the game is English, and the vocabulary here is police, not army: "code 100", "DB",
    "priority one";
  - a line has to match the moment it plays in, or it is a lie about what is happening.

THE TAKES, BY WHAT THEY SAY
---------------------------
contact_01  "Target located."
contact_02  "Confirmed, priority one sighted."
contact_03  "Hold it right there."
contact_04  "What was that?"
kill_01     "Target down."
kill_02     "Priority one, target down."
invest_01   "We got a DB report."
invest_02   "We'll find him."
invest_03   "Searching for suspect."
perim_01    "Clear, code 100."

kill_01 and kill_02 say nearly the same thing. kill_02 is the priority call, and neither repeats inside
one scene, so they alternate across a fight instead of landing on top of each other.

FILE NAMES ARE THE TAGS
-----------------------
  radio_<kind>_<n>.ogg             kind is contact, kill, invest or perim
  radio_<place>_<kind>_<n>.ogg     the same, tied to one map (radio_port_contact_02.ogg)

A name with no kind is never played: an untagged take is one nobody has listened to, and guessing what
it says is how the wrong line lands in the wrong scene. A take tagged for another map never plays on
this one, so a line that names a street cannot land in the wrong district.

WHEN IT SPEAKS
--------------
FpsGame pushes the scene once a second: distance to the closest living enemy, seconds since the last
shot by anyone, seconds since the last man went down, whether police are alive within 70 m, whether the
player is alone under a roof, whether a cutscene is playing, and which map this is.

  kill    a man went down in the last 8 s
  contact a living enemy is within 45 m
  invest  no shot for 20 s and an enemy within 90 m: they are hunting, not fighting
  perim   no shot for 20-120 s and no enemy within 60 m: the fight is over

Silent when: a cutscene is playing; the player is alone inside (a roof over him, no squad mate within
18 m); no street police alive within 70 m; or the moment calls for no line at all. A search line never
plays during a firefight, and "target down" never plays without a kill.

Mono, 22-44 kHz.

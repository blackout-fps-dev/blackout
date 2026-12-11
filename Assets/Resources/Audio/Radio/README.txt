Police radio takes. Drop them here and they play on the next build; no code change.

  radio_01.ogg  radio_02.ogg  ...

Rules this pack lives by, from the user's own decisions:
  - it is background radio, never a squad bark: RadioChatter plays it at 0.11 against barks at 1.0,
    filtered (low pass 1900 Hz, high pass 420 Hz) and from a point 16-34 m away, never at the player;
  - every voice in the game is English. An Arabic take here breaks the rule he set, so the takes have
    to be English or wordless radio noise.

It only speaks when the street matches the line. FpsGame pushes the scene once a second and the bed
stays silent when:
  - a cutscene is playing;
  - the player is alone inside a building (a roof over him and no squad mate within 18 m);
  - no street police are alive within 70 m, so there is nobody whose set this could be;
  - nothing is happening (no shot in 25 s and no enemy within 45 m).

Tag a take to keep one district's traffic off another district's air. Any map name in the file name
does it:

  radio_03.ogg              any map
  radio_port_03.ogg         only where the map is PORT
  radio_nightmarket_03.ogg  only on that map

A take tagged for another map never plays. Untagged takes play anywhere.

Mono, 22-44 kHz.

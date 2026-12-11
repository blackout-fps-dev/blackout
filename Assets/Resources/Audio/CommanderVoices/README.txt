Commander voice, 26 lines. Generated with Piper (MIT), model en_GB-alba-medium (CC BY 4.0, see
Assets/Resources/Audio/CREDITS_AUDIO.txt for the full credit).

The file names are the slots CommanderVoice.cs loads, in order:

  cv_contact.ogg      01  "Contact"                       he is in the stairwell
  cv_order_a.ogg      02a Saif, take left
  cv_order_b.ogg      02b Omar, cover the door
  cv_move.ogg         03  Ziad, on your side, move
  cv_grenade.ogg      04  Grenade, break
  cv_hold_a.ogg       05a Tariq, hold the corner
  cv_hold_b.ogg       05b Do not let him through
  cv_behind.ogg       06  Hassan, behind you
  cv_flank.ogg        07  Murad, flank him now
  cv_reload_push.ogg  08  Rami, reload and push
  cv_revive.ogg       09  Khalid, get up
  cv_man_down.ogg     10  Saif is down
  cv_losing.ogg       11  Badr, he is killing us
  cv_lockdown.ogg     12  Nobody leaves this block
  cv_burn.ogg         13  Fares, burn it
  cv_suppress_a.ogg   14a Nabil, keep him pinned
  cv_suppress_b.ogg   14b Do not let him breathe
  cv_roof.ogg         15  Shadi, on the roof
  cv_rally.ogg        16  Yasser, with me
  cv_taunt_kill.ogg   17  Hear me, player
  cv_alone_a.ogg      18a You are alone, player
  cv_alone_b.ogg      18b Nobody is coming
  cv_taunt_fight.ogg  19  Fight like a man
  cv_last_a.ogg       20a Last chance, player
  cv_last_b.ogg       20b Walk out and live
  cv_last_stand.ogg   21  Hang your body

Wired to events, not to a rotation: contact (a squadmate's first spot), man_down (inside Down()),
revive (inside Revive()), losing and alone (counted in Down() the moment a mate goes down), lockdown
(a wave starts), taunt_kill (a rival falls to the player's own fire or grenade).

Installed but not yet played by anything: order_a/b, move, grenade, hold_a/b, behind, flank,
reload_push, burn, suppress_a/b, roof, rally, taunt_fight, last_a/b, last_stand. They are in the
table so they can be tied to real AI events without touching the audio.

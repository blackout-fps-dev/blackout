# Adding a weapon

One step: drop the model in and add its entry to `WeaponCatalog.cs`. There is nothing to tune by hand, and
nothing to type about size.

## The step

1. Put the model in `Assets/StreamingAssets/Weapons/<name>.glb`.
2. Add an entry to `WeaponCatalog.All` in `Assets/Scripts/WeaponCatalog.cs` with `modelKey = "<name>"` and
   the calibre and handling fields beside the other entries.
3. That is it. The viewmodel measures the weapon when the rig comes up.

## Why there is nothing to tune

`Assets/FPArmsTest/WeaponFit.cs` derives the size from the arm, not from the weapon:

- `Palm(anim)` is the point a rifle is held at, between the wrist bone and the middle knuckle.
- `ArmReach(anim)` is shoulder to palm on the rig as it stands.
- `GripToButt(weapon, gripSocket)` measures the weapon's own geometry, grip socket to the butt of the stock.
- `ScaleFor(...)` is `ArmReach / GripToButt`, so the grip lands in the palm and the butt reaches the shoulder
  line. If the arms model changes, the weapon follows.

The weapon needs one named node: `Socket_Grip`, the point the hand holds. `Socket_Muzzle` gives the barrel
axis and `Socket_Handguard` gives the fore-end, and those two are used for the on-screen length readout.
A model without them gets the warnings below, not a silent wrong size.

## When the automatic measure fails

`ScaleFor` returns -1 rather than guessing, and the rig must log it with the weapon's name, like this:

    WEAPONFIT: <weapon name> has no usable grip-to-butt measure (grip socket <yes/no>, geometry <n> renderers,
    measured <x.xx> m) - this weapon needs a marked grip point

That line means the weapon's shape defeats the measure: no `Socket_Grip`, no renderable geometry, or a box so
symmetric that the butt cannot be told from the muzzle. The fix for that one weapon is to mark its grip point
in the model. It is not a reason to add a fallback scale, because a fallback scale is the hand-tuned number
this rule exists to remove.

## What must not come back

- A scale field on the weapon prefab or in `WeaponCatalog`. If a weapon needs a different size, the measure is
  wrong, not the weapon.
- A distance typed in metres from the eye to the weapon. That number was 0.40 m for three builds and it is
  what put a life-size rifle across two thirds of the screen.

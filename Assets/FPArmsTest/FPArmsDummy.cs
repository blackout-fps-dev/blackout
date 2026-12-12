using UnityEngine;

// A MOVING TARGET FOR THE TEST SCENE, AND NOTHING MORE.
//
// The game's enemy is FpsGame.Enemy: an inner class of a ten thousand line file that spawns from the game's own
// maps and needs the game's Prepare to exist. It cannot be instantiated in this scene without dragging the game
// in, so this is not an enemy and does not pretend to be one. It is a human-sized capsule that walks a line,
// ducks behind a barrier when it is hit, and fires back with a muzzle flash - so distances can be judged and the
// weapon can be measured against something that moves and reacts.
//
// Size is the point: 1.80 m tall and 0.50 m wide, standing on the ground, at the 12 m line of the marked street.
public class FPArmsDummy : MonoBehaviour
{
    public float Left = -1.3f, Right = 1.3f, WalkSpeed = 0.9f, DuckTime = 1.6f, FireEvery = 2.2f;
    public int Hits;

    Transform body, flash;
    int dir = 1;
    float duck, fireCd, flashT;

    public void Build(Transform bodyT, Transform flashT)
    {
        body = bodyT;
        flash = flashT;
        if (flash != null) flash.gameObject.SetActive(false);
        fireCd = FireEvery;
    }

    // what a shot does to it: down behind cover, then back up
    public void Hit() { Hits++; duck = DuckTime; }

    void Update()
    {
        float dt = Time.deltaTime;

        if (duck > 0f)
        {
            duck -= dt;
            if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, 64f);
            if (flash != null && flash.gameObject.activeSelf) flash.gameObject.SetActive(false);
            return;
        }
        if (body != null) body.localRotation = Quaternion.identity;

        Vector3 p = transform.localPosition;
        p.x += dir * WalkSpeed * dt;
        if (p.x > Right) { p.x = Right; dir = -1; }
        if (p.x < Left) { p.x = Left; dir = 1; }
        transform.localPosition = p;

        fireCd -= dt;
        if (fireCd <= 0f)
        {
            fireCd = FireEvery;
            flashT = 0.08f;
            if (flash != null) flash.gameObject.SetActive(true);
        }
        if (flashT > 0f)
        {
            flashT -= dt;
            if (flashT <= 0f && flash != null) flash.gameObject.SetActive(false);
        }
    }
}

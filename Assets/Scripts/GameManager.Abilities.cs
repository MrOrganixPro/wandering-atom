using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The Excited Atom's Lab abilities (it brings the one equipped in the Lab):
///  - Electrodash: burns the outermost electron to overcharge and jump instantly a fixed
///    distance the way you aim, untouchable on the way and for a moment after.
///  - Electroblast: burns the outermost electron into a huge ray to the edge of the screen
///    that vaporizes every enemy in it and shoves dust and black holes away.
/// And the Alkali Metal character's (while an alkali metal, see GameManager.Traits): its outermost electron is thrown
/// at the aimed point, explodes there and comes back (AlkaliShot).
/// Used from the HUD button: time stops, the mouse aims (a preview shows what will happen),
/// a click fires, Esc / right click / the button again cancels without spending anything.
/// </summary>
public partial class GameManager
{
    [Header("Excited Atom abilities (Lab)")]
    [Tooltip("Electrodash: how far the atom jumps (world units).")]
    public float dashDistance = 5f;
    public float dashCooldown = 4f;
    [Tooltip("Electrodash: seconds the atom stays untouchable after landing.")]
    public float dashInvulnerable = 0.5f;
    [Tooltip("Electrodash: the atom leaves the dash at least this share of its top speed...")]
    public float dashExitShare = 0.7f;
    [Tooltip("...plus this much per Speed upgrade (past 1 it's over the speed limit for a moment, like the booster).")]
    public float dashExitPerSpeed = 0.05f;

    /// <summary>The share of top speed a dash leaves the atom with (grows with Speed upgrades, can pass 1).</summary>
    public float DashExitShare => dashExitShare + upgSpeed * dashExitPerSpeed;
    public float blastCooldown = 10f;
    [Tooltip("Electroblast: width of the ray (world units).")]
    public float blastWidth = 2.4f;
    [Tooltip("Electroblast: how hard dust and black holes in the ray are pushed (1 = a full push; see Hazard.Shove).")]
    public float blastHazardPush = 1f;

    public static readonly Color DashColor = new Color(0.55f, 0.85f, 1f);
    public static readonly Color BlastColor = new Color(1f, 0.92f, 0.55f);

    bool abilityAiming;
    int aimStartFrame;
    float abilityCooldown;
    Vector2 aimDir = Vector2.right;
    float aimDistance;
    AbilityAim aimFx;

    public enum AbilityKind { None, Dash, Blast, Throw }

    /// <summary>
    /// The ability the atom has right now: the Excited Atom's (equipped in the Lab), or the Alkali
    /// Metal character's electron throw while its electron count is an alkali metal.
    /// </summary>
    public AbilityKind Ability
    {
        get
        {
            if (character == Character.Excited)
                return Lab.ExcitedAbility == LabPerk.NobleDash ? AbilityKind.Dash
                     : Lab.ExcitedAbility == LabPerk.NobleBlast ? AbilityKind.Blast : AbilityKind.None;
            return IsAlkali ? AbilityKind.Throw : AbilityKind.None;
        }
    }
    public bool AbilityAiming => abilityAiming;
    float AbilityCooldownTime(AbilityKind k) =>
        k == AbilityKind.Dash ? dashCooldown : k == AbilityKind.Blast ? blastCooldown : AlkaliCooldownTime;
    /// <summary>1 right after use (or while the alkali electron is out), 0 when ready again.</summary>
    public float AbilityCooldown01
    {
        get
        {
            AbilityKind k = Ability;
            if (k == AbilityKind.None) return 0f;
            if (k == AbilityKind.Throw && AlkaliShot.Out) return 1f;
            return Mathf.Clamp01(abilityCooldown / Mathf.Max(0.01f, AbilityCooldownTime(k)));
        }
    }
    public bool AbilityHasElectron => pendulum != null && pendulum.BallCount > 0;
    public bool AbilityReady => Ability != AbilityKind.None && abilityCooldown <= 0f && AbilityHasElectron
                                && !(Ability == AbilityKind.Throw && AlkaliShot.Out)
                                && state == State.Playing && !teaching;
    /// <summary>Set by GameUI while the pointer is over the ability button (its own click toggles aiming).</summary>
    public bool PointerOverAbilityButton { get; set; }

    /// <summary>The HUD button: starts aiming, or cancels it if already aiming.</summary>
    public void ToggleAbilityAim()
    {
        if (abilityAiming) { EndAbilityAim(); Sfx.Play("tick", 0.5f); return; }
        if (pendulum != null && pendulum.BreachBusy) return;   // breaking into the next sector
        if (!AbilityReady) { Sfx.Play("full", 0.5f); return; }
        abilityAiming = true;
        aimStartFrame = Time.frameCount;
        Time.timeScale = 0f;
        if (aimFx == null) aimFx = AbilityAim.Create();
        Sfx.Play("aim", 0.6f);
    }

    /// <param name="resumeTime">False when the caller sets the time scale itself (state changes, new level).</param>
    void EndAbilityAim(bool resumeTime = true)
    {
        abilityAiming = false;
        if (aimFx != null) aimFx.Hide();
        if (resumeTime && state == State.Playing && !teaching) Time.timeScale = 1f;
    }

    /// <summary>While frozen: follow the pointer, then fire on a click or cancel.</summary>
    void UpdateAbilityAim()
    {
        AbilityKind ability = Ability;
        if (ability == AbilityKind.None || pendulum == null || !AbilityHasElectron) { EndAbilityAim(); return; }

        Vector2 origin = pendulum.PivotPosition;
        // The Alkali throw is measured from the electron it throws (the outermost), not the atom.
        if (ability == AbilityKind.Throw) pendulum.OutermostPosition(out origin);
        var pointer = Pointer.current;
        bool pointing = pointer != null && cam != null;
#if UNITY_EDITOR
        if (ReplayHooks.Active) pointing = true;   // a scripted regression replay (editor only)
#endif
        if (pointing)
        {
            Vector2 w;
#if UNITY_EDITOR
            if (ReplayHooks.Active) w = ReplayHooks.AimPoint; else
#endif
            {
                Vector2 sp = pointer.position.ReadValue();
                w = View25D.ScreenToPlane(sp);
            }
            Vector2 d = w - origin;
            if (d.sqrMagnitude > 0.04f) aimDir = d.normalized;
            aimDistance = Mathf.Min(d.magnitude, AlkaliThrowRange);
        }

        Vector2 throwTo = origin + aimDir * aimDistance;
        if (ability == AbilityKind.Dash) aimFx.ShowDash(origin, origin + aimDir * dashDistance, pendulum.BallCount, DashColor);
        else if (ability == AbilityKind.Blast) aimFx.ShowBlast(origin, aimDir, BlastLength, blastWidth, BlastColor);
        else aimFx.ShowThrow(origin, throwTo, AlkaliThrowRange, AlkaliBlastRadius, AlkaliColor);

        if (Time.frameCount == aimStartFrame) return;   // the click that opened it
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        bool cancel = (kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame);
#if UNITY_EDITOR
        if (ReplayHooks.Active) cancel = false;
#endif
        if (cancel)
        {
            EndAbilityAim();
            Sfx.Play("tick", 0.5f);
            return;
        }
        bool clicked = pointer != null && pointer.press.wasPressedThisFrame && !PointerOverAbilityButton;
        bool spaced = kb != null && kb.spaceKey.wasPressedThisFrame;   // Space fires at the current aim
#if UNITY_EDITOR
        if (ReplayHooks.Active) { clicked = false; spaced = ReplayHooks.Fire; }
#endif
        if (clicked || spaced)
        {
            EndAbilityAim();
            if (ability == AbilityKind.Dash) FireDash(origin);
            else if (ability == AbilityKind.Blast) FireBlast(origin);
            else FireThrow(throwTo);
            if (clicked) PendulumController.SuppressInputFrame = Time.frameCount;   // this click doesn't also grab the thruster
        }
    }

    float BlastLength => HalfExtents.magnitude * 2.2f;   // past the edge of the screen from anywhere on it

    /// <summary>Alkali metal: the outermost electron flies to 'to', explodes and comes back.</summary>
    void FireThrow(Vector2 to)
    {
        if (!pendulum.ThrowOutermost(out Vector2 from)) return;
        AlkaliShot.Launch(from, to, this);
        abilityCooldown = AlkaliCooldownTime;
        Sfx.Play("boost", 0.6f);
    }

    void FireDash(Vector2 from)
    {
        if (!pendulum.SacrificeOutermost(DashColor, out _)) return;
        Vector2 to = from + aimDir * dashDistance;
        pendulum.Dash(to - from, dashInvulnerable, DashExitShare);
        abilityCooldown = dashCooldown;

        // An overcharged streak along the path, and a flash at both ends.
        for (int i = 0; i <= 14; i++)
        {
            Vector2 p = Vector2.Lerp(from, to, i / 14f);
            for (int k = 0; k < 3; k++)
                ParticleBursts.Emit(p, Random.insideUnitCircle * 3f + aimDir * 2f, Color.Lerp(DashColor, Color.white, Random.value * 0.6f),
                    0.12f, 0.25f + Random.value * 0.25f, 5f);
        }
        ShockRing.Spawn(from, 1.6f, DashColor);
        ShockRing.Spawn(to, 2.4f, Color.white);
        ParticleBursts.Burst(to, DashColor, 24, 8f, 0.25f, 0.5f);
        AbilityAim.Streak(from, to, 0.7f, DashColor, 0.35f);
        Sfx.Play("boost", 0.9f);
        Sfx.Play("zap", 0.5f);
        AddShake(0.25f);
    }

    void FireBlast(Vector2 origin)
    {
        if (!pendulum.SacrificeOutermost(BlastColor, out _)) return;
        abilityCooldown = blastCooldown;
        float length = BlastLength, half = blastWidth * 0.5f;
        Vector2 dir = aimDir;

        // Every enemy in the ray is vaporized.
        for (int i = EnemyMover.All.Count - 1; i >= 0; i--)
        {
            var e = EnemyMover.All[i];
            if (e == null || e.IsDead) continue;
            if (InRay(e.Position, e.radius, origin, dir, length, half)) e.Vaporize(BlastColor);
        }
        // Dust and black holes are shoved out of the way, along the ray (off the screen).
        foreach (var h in Hazard.All)
        {
            if (h == null) continue;
            float r = h.Type == HazardType.Asteroid ? h.radius : h.radius + 0.6f;
            if (!InRay(h.transform.position, r, origin, dir, length, half)) continue;
            h.Shove(dir, blastHazardPush);
            ParticleBursts.Burst(h.transform.position, BlastColor, 18, 7f, 0.3f, 0.5f);
        }

        AbilityAim.Streak(origin, origin + dir * length, blastWidth, BlastColor, 0.55f);
        ShockRing.Spawn(origin, 2.6f, BlastColor);
        for (int i = 0; i < 40; i++)
        {
            float t = Random.value * length;
            Vector2 side = new Vector2(-dir.y, dir.x) * Random.Range(-half, half);
            ParticleBursts.Emit(origin + dir * t + side, dir * Random.Range(4f, 10f) + Random.insideUnitCircle * 2f,
                Color.Lerp(BlastColor, Color.white, Random.value * 0.5f), 0.14f, 0.3f + Random.value * 0.3f, 3f);
        }
        Sfx.Play("explode", 0.7f);
        Sfx.Play("zap", 0.8f);
        AddShake(0.6f);
    }

    static bool InRay(Vector2 p, float r, Vector2 origin, Vector2 dir, float length, float half)
    {
        Vector2 rel = p - origin;
        float along = Vector2.Dot(rel, dir);
        if (along < -r || along > length + r) return false;
        float across = Mathf.Abs(rel.x * dir.y - rel.y * dir.x);
        return across <= half + r;
    }
}

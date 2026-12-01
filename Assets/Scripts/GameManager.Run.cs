using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>GameManager (partial): a run from start to end: the story, levels starting and ending, and the menu actions.</summary>
public partial class GameManager
{
    // ---------------------------------------------------------------- story

    /// <summary>Replay the story from the title screen (the music fades out while it plays).</summary>
    public void PlayStory()
    {
        if (state != State.Title || OverlayOpen) return;
        runAfterStory = false;
        SetState(State.Story);
    }

    bool runAfterStory;   // the story was opened by the first PLAY: start the run when it ends

    /// <summary>Called by GameUI when the story ends or is skipped: into the first run, or back to the title.</summary>
    public void EndStory()
    {
        if (state != State.Story) return;
        PlayerPrefs.SetInt(StorySeenKey, 1);
        PlayerPrefs.Save();
        StartMusic();
        if (runAfterStory)
        {
            runAfterStory = false;
            BeginRun();
        }
        else SetState(State.Title);
    }

    // --------------------------------------------------------------- levels

    void SetState(State s)
    {
        if (s != State.Playing && abilityAiming) EndAbilityAim(false);
        if (s != State.Playing && s != State.Paused) AlkaliShot.ReturnAll();   // a thrown electron rejoins at once
        state = s;
        stateTime = 0f;
    }

    /// <summary>3, 3, 4, 4, 5, 5, ... with the default settings.</summary>
    int StarsForLevel(int l)
    {
        int every = Mathf.Max(1, levelsPerExtraStar);
        return baseStarsPerLevel + (l + every - 1) / every;
    }

    /// <summary>orbsPerLevel, +1 every levelsPerExtraOrb levels, + the Lab's extra electrons; the Excited Atom multiplies the total.</summary>
    int OrbsForLevel(int l)
    {
        int n = orbsPerLevel + l / Mathf.Max(1, levelsPerExtraOrb) + Lab.Level(LabPerk.ExtraElectrons);
        if (character == Character.Excited) n *= Mathf.Max(1, excitedOrbMultiplier);
        return n;
    }

    /// <param name="hardReset">Start fresh: full health, no balls, stopped (used after dying / from the title).
    /// Otherwise health and balls carry over from the previous level.</param>
    void StartLevel(int l, bool hardReset)
    {
        level = Mathf.Max(1, l);
        BeginTemporarySector(hardReset);   // the temporary upgrades still to come go to work (none on a fresh run)
        ResetBreachSequence();
        hurtThisLevel = false;
        levelFlawless = false;
        teaching = false;
        lessonQueue.Clear();
        if (abilityAiming) EndAbilityAim(false);   // the level sets the time scale itself
        abilityCooldown = 0f;
        AlkaliShot.ReturnAll();
        SuperconductOnLevelStart();
        if (hardReset) ResetConductivity();
        // Quanta for this level; the ones earned last level (a filled energy level) are new.
        levelQuanta = CoinsPerLevel;
        newQuanta = character == Character.Challenger ? 0 : Mathf.Min(pendingNewQuanta, levelQuanta);
        pendingNewQuanta = 0;
        if (hardReset) lives = MaxHealth;
        for (int i = 0; i < guideTargets.Length; i++) guideTargets[i] = null;
        if (!(hardReset && level == 1) && upgRegen > 0 && lives < MaxHealth)
        {
            lives++;   // Regeneration (rare upgrade)
            Sfx.Play("heal");
            ParticleBursts.Burst(pendulum.PivotPosition, Pickup.HeartColor, 24, 6f, 0.3f, 0.8f);
        }
        levelCoins = 0;
        float find = FindMultiplier;   // the Lonely Ion finds twice as much
        heartAvailable = Random.value < heartChancePerLevel * find * (TemporaryActive(UpgradeType.StableField) ? 4f : 1f);   // (Stable Field: 4x)
        heartTimer = Random.Range(heartMinInterval, heartMaxInterval);
        // Lab Stabilizers: a level that starts below max stability may have a stability point
        // lying around from the start (+5% per level of research).
        if (lives < MaxHealth && Random.value < Lab.StabilityPickupPerLevel * Lab.Level(LabPerk.StabilityPickup) * find)
        {
            heartAvailable = true;
            heartTimer = 0.5f;
        }
        neutrinoPickupPending = Random.value < (neutrinoPickupChance + Lab.NeutrinoPickupPerLevel * Lab.Level(LabPerk.NeutrinoPickup)) * find;
        if (TemporaryActive(UpgradeType.NeutrinoFlux)) neutrinoPickupPending = true;   // Neutrino Flux: one every sector
        neutrinoPickupTimer = Random.Range(neutrinoPickupDelay.x, neutrinoPickupDelay.y);
        // Lab Ghost Trail: the Lonely Ion always gets one more neutrino drifting through the level.
        ionNeutrinoTimer = character == Character.Challenger && Lab.Has(LabPerk.IonNeutrino)
            ? Random.Range(neutrinoPickupDelay.x * 0.5f, neutrinoPickupDelay.y * 0.6f) : -1f;
        starsNeeded = StarsForLevel(level);
        if (TemporaryActive(UpgradeType.ConcentratedLight)) starsNeeded = (starsNeeded + 1) / 2;   // half, rounded up (7 -> 4)
        starsCollected = 0;
        starsSpawned = 0;
        levelTime = 0f;
        hitStop = 0f;
        Time.timeScale = 1f;

        ClearPickups();
        if (TemporaryActive(UpgradeType.CleanVacuum)) ClearHazards();   // Clean Vacuum: nothing drifting about
        if (hardReset)
        {
            ParticleBursts.ClearAll();
            ClearHazards();
        }
        asteroidTimer = Random.Range(asteroidInterval.x, asteroidInterval.y) * 0.4f;
        wellTimer = Random.Range(wellInterval.x, wellInterval.y) * 0.5f;
        pendulum.ResetState(hardReset);
        spawner.levelOnly = character == Character.Challenger;   // the Lonely Ion: enemies scale by level alone
        spawner.Begin(level);
        TopUpStars();
        for (int i = 0; i < levelQuanta; i++)
        {
            Pickup q = SpawnPickup(PickupKind.Coin, coinMinDistance, coinMaxDistance);
            if (i >= levelQuanta - newQuanta) q.MarkNew();   // just unlocked: shown off on the map
            extras.Add(q);
        }
        // A fixed number of orbs, all placed at the start. The Lonely Ion holds none, but still
        // gets them: a Recycler can turn them into quanta or stability.
        if (pendulum.Capacity > 0 || character == Character.Challenger)
            for (int i = 0, n = OrbsForLevel(level) * (TemporaryActive(UpgradeType.ElectronShower) ? 2 : 1); i < n; i++)   // (Electron Shower: 2x)
                orbs.Add(SpawnPickup(PickupKind.Orb, orbMinDistance, orbMaxDistance));

        levelStartCoinProgress = coinRecycleProgress;
        levelStartHeartProgress = heartRecycleProgress;
        SetBest(level);

        Sfx.Play("levelStart");
        SetState(State.Playing);
    }

    void CompleteLevel()
    {
        spawner.ClearAll(true);
        PopLeftoverPickups();
        Sfx.Play("levelComplete");
        AddShake(0.3f);
        ParticleBursts.Burst(pendulum.PivotPosition, Pickup.Gold, 40, 9f, 0.35f, 1f);

        SetBest(level + 1);

        // Not a scratch on the core all level: a neutrino.
        // The Lonely Ion gets a free one every level too.
        levelFlawless = !hurtThisLevel;
        LevelNeutrinos = (levelFlawless ? 1 : 0) + (character == Character.Challenger ? Mathf.Max(0, ionNeutrinosPerLevel) : 0);
        neutrinos += LevelNeutrinos;

        SetState(State.LevelComplete);
    }

    void EndGame()
    {
        // Out of stability: the core shakes apart and explodes; the game over screen follows.
        spawner.StopSpawning();
        pendulum.BeginMeltdown();
        SetState(State.Dying);
    }

    void SetPaused(bool paused)
    {
        if (paused && state == State.Playing)
        {
            Time.timeScale = 0f;
            SetState(State.Paused);
        }
        else if (!paused && state == State.Paused)
        {
            Time.timeScale = 1f;
            SetState(State.Playing);
        }
    }

    // ------------------------------------------------------ menu actions (UI buttons)

    /// <summary>Fresh run from level 1 with no upgrades.</summary>
    public void NewRun()
    {
        if (state != State.Title && state != State.GameOver && state != State.Paused) return;
        // The first PLAY ever tells the story first; the run starts when it ends.
        if (state == State.Title && PlayerPrefs.GetInt(StorySeenKey, 0) == 0)
        {
            if (OverlayOpen) return;
            runAfterStory = true;
            SetState(State.Story);
            return;
        }
        // Every PLAY goes through the selection screen ("pick your ATOM"; GameUI calls StartRun),
        // even before anything is researched (the locked ones show what there is to unlock).
        if (state != State.Paused)
        {
            if (!OverlayOpen) GameUI.OpenChooser();
            return;
        }
        BeginRun();
    }

    /// <summary>A fresh run, starting as 'c' (a character bought in the Lab, or None).</summary>
    public void StartRun(Character c)
    {
        if (state != State.Title && state != State.GameOver && state != State.Paused) return;
        BeginRun(Lab.CharacterUnlocked(c) ? c : Character.None);
    }

    void BeginRun(Character startAs = Character.None)
    {
        if (state == State.Paused) PayResearch();   // an abandoned run still pays
        Time.timeScale = 1f;
        ResetUpgrades();
        if (startAs != Character.None)
        {
            character = startAs;
            if (startAs == Character.Challenger) upgOrbitals = 0;   // the ion holds no electrons
            Codex.See(Codex.Upgrade(CharacterCard(startAs)));
            ApplyUpgrades();
        }
        StartLevel(1, true);
    }

    /// <summary>
    /// The run ended (or was abandoned): pay its Research Data. A run that is retried and ends
    /// again only pays what it gained since (going deeper, a bigger atom).
    /// </summary>
    void PayResearch()
    {
        int value = Lab.RunValue(runMaxElectrons, level);
        int gain = Mathf.Max(0, value - runPaid);
        runPaid = Mathf.Max(runPaid, value);
        Lab.AddData(gain);
        bool record = Lab.SubmitRun(value);
        LastPayout = new Payout
        {
            atomicNumber = runMaxElectrons, level = level, value = value, gain = gain, bank = Lab.Data,
            record = record, bonus = Lab.ResearchMultiplier - 1f,
        };
        PayoutVersion++;
    }

    /// <summary>Replay the current level from the start, keeping the run's upgrades.</summary>
    public void RetryLevel()
    {
        if (state != State.GameOver && state != State.Paused) return;
        Time.timeScale = 1f;
        coinRecycleProgress = levelStartCoinProgress;
        heartRecycleProgress = levelStartHeartProgress;
        StartLevel(level, true);
    }

    public void Pause() => SetPaused(true);
    public void Resume() => SetPaused(false);

    /// <summary>Abandon the run and go back to the title screen.</summary>
    public void QuitToTitle()
    {
        if (state != State.Paused && state != State.GameOver) return;
        if (state == State.Paused) PayResearch();   // an abandoned run still pays
        Time.timeScale = 1f;
        hitStop = 0f;
        spawner.ClearAll(false);
        ClearPickups();
        ClearHazards();
        ParticleBursts.ClearAll();
        ResetUpgrades();
        pendulum.ResetState(true);
        ResetBreachSequence();
        lives = MaxHealth;
        SetState(State.Title);
    }

    public static bool CanQuitApp =>
        !Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer;

    public void QuitApp()
    {
        if (CanQuitApp) Application.Quit();
    }
}

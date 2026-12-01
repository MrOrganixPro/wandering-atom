using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>GameManager (partial): the upgrade cards: what is offered, picking one, applying the run's upgrades, their texts.</summary>
public partial class GameManager
{
    // ------------------------------------------------------------- upgrades

    /// <summary>Runs are no longer saved: remove what older versions stored.</summary>
    static void ClearOldSave()
    {
        string[] keys = { "MaxHealth", "Speed", "Thrust", "Torque", "BallArmor", "GameChanger", "BallSize",
            "PickupRange", "Repel", "Booster", "Regeneration", "FireRate", "TurretRange", "Insight",
            "CoinRecycler", "HealthRecycler", "CoinRecycleProgress", "HeartRecycleProgress" };
        PlayerPrefs.DeleteKey(LevelKey);
        foreach (var k in keys) PlayerPrefs.DeleteKey(UpgradeKeyPrefix + k);
        PlayerPrefs.Save();
    }

    void SetBest(int reached)
    {
        if (reached <= bestLevel) return;
        bestLevel = reached;
        PlayerPrefs.SetInt(BestKey, bestLevel);
        PlayerPrefs.Save();
    }

    void ResetUpgrades()
    {
        neutrinos = Lab.Level(LabPerk.StartNeutrino);   // Lab: start with neutrinos
        runMaxElectrons = 0;
        runPaid = 0;
        secondWindUsed = false;
        shellsFilled = pendingNewQuanta = newQuanta = 0;
        upgMaxHealth = upgSpeed = upgTorque = upgOrbitals = upgBallArmor = 0;
        upgBallSize = upgPickupRange = upgRepel = upgBooster = upgRegen = 0;
        upgFireRate = upgTurretRange = 0;
        upgInsight = upgCoinRecycler = upgHealthRecycler = 0;
        upgSpin = upgGroundState = upgPhotoelectric = upgResonance = 0;
        upgMutatedQuanta = upgMutatedElectrons = 0;
        coinRecycleProgress = heartRecycleProgress = 0;
        rarePity = characterPity = 0;
        ResetTraits();
        character = Character.None;
        upgOrbitals = Lab.Level(LabPerk.StartOrbital);   // Lab: start with New Orbitals
        ApplyUpgrades();
    }

    void ApplyUpgrades()
    {
        if (pendulum == null) return;

        // New Orbitals grow the shells; Characters reshape them.
        int layoutKey = (int)character + 16 * upgOrbitals + (upgGroundState << 24);
        if (appliedLayout != layoutKey)
        {
            appliedLayout = layoutKey;
            int[] caps = ShellLayoutFor(upgOrbitals);
            float[] lens = ShellLengthsFor(caps.Length);
            // Ground State: every energy level sits closer to the core.
            float closer = Mathf.Max(0.3f, 1f - upgGroundState * groundStatePerUpgrade);
            for (int i = 0; i < lens.Length; i++) lens[i] *= closer;
            // Radiant: the inner orbital's electrons carry emitters (they orbit and can be hit
            // like any electron).
            bool radiant = character == Character.Spaceship && caps.Length > 0;
            if (radiant)
            {
                pendulum.SetShellLayout(caps, lens);
            }
            else if (character == Character.Challenger)
            {
                pendulum.SetShellLayout(new int[0], new float[0]);          // no balls at all
            }
            else
            {
                pendulum.SetShellLayout(caps, lens);
            }
            pendulum.SetTurretShell(radiant);
        }

        pendulum.ApplyUpgrades(
            1f + upgSpeed * speedPerUpgrade,
            1f + upgSpeed * thrustPerUpgrade,
            upgTorque * torquePerUpgrade,
            upgTorque * turnAuthorityPerTorque,
            character == Character.Challenger || character == Character.Conductive ? 0 : upgBallArmor);
        pendulum.ApplyExtraUpgrades(
            1f + upgBallSize * ballSizePerUpgrade,
            upgPickupRange * pickupRangePerUpgrade,
            upgRepel,
            upgBooster);
        pendulum.SetSpinMultiplier(1f + upgSpin * spinPerUpgrade);   // Angular Momentum
        pendulum.ApplyTurretUpgrades(
            1f + upgFireRate * fireRatePerUpgrade,
            upgTurretRange * turretRangePerUpgrade,
            Lab.Has(LabPerk.RadiantWaves),    // Lab Decay Waves
            Lab.Has(LabPerk.RadiantSides));   // Lab Critical Mass (it took over Decay on All Sides' place and saved name)
    }

    void BeginUpgradeChoices()
    {
        pendingChoices = levelCoins;
        choiceTotal = levelCoins;
        refundTotal = 0;
        choiceIndex = 0;
        pickNumber = 0;
        upgradeFinishing = false;
        levelCoins = 0;
        RollOffer();
        Time.timeScale = 0f;
        SectorGlass.Clear();   // (the view stays where the breach left it)
        SetState(State.Upgrade);
    }

    /// <summary>
    /// Normal upgrades come in two groups (not shown differently on the cards):
    /// Essentials (repair, max health, speed, torque, new orbital) and Extras (everything else).
    /// </summary>
    public static bool IsEssential(UpgradeType u) =>
        u == UpgradeType.Heal || u == UpgradeType.MaxHealth || u == UpgradeType.Speed
        || u == UpgradeType.Torque || u == UpgradeType.Orbital;


    /// <summary>Every normal upgrade that may be offered right now: Essentials and Extras.</summary>
    void OfferCandidates(out List<UpgradeType> essentials, out List<UpgradeType> extras)
    {
        essentials = new List<UpgradeType> { UpgradeType.MaxHealth };
        essentials.Add(UpgradeType.Speed);
        essentials.Add(UpgradeType.Torque);
        // New Orbital: never for the ion (it holds no electrons).
        if (character != Character.Challenger) essentials.Add(UpgradeType.Orbital);
        if (lives <= MaxHealth - 2) essentials.Add(UpgradeType.Heal);   // only when down at least two hearts

        // Extras.
        extras = new List<UpgradeType>();
        // Ball Armor: only if one is banked (one per N levels), under the cap, and balls exist at all.
        if (character != Character.Challenger && character != Character.Conductive && BallArmorBanked > 0) extras.Add(UpgradeType.BallArmor);
        if (character != Character.Challenger && upgBallSize < maxBallSizeUpgrades) extras.Add(UpgradeType.BallSize);
        if (upgPickupRange < maxPickupRangeUpgrades) extras.Add(UpgradeType.PickupRange);
        if (upgRepel < maxRepelUpgrades) extras.Add(UpgradeType.Repel);
        if (upgBooster < maxBoosterUpgrades) extras.Add(UpgradeType.Booster);
        if (character != Character.Challenger && upgSpin < maxSpinUpgrades) extras.Add(UpgradeType.AngularMomentum);
        if (character != Character.Challenger && upgGroundState < maxGroundStateUpgrades) extras.Add(UpgradeType.GroundState);
        if (character == Character.Spaceship)
        {
            if (upgFireRate < maxFireRateUpgrades) extras.Add(UpgradeType.FireRate);
            if (upgTurretRange < maxTurretRangeUpgrades) extras.Add(UpgradeType.TurretRange);
        }
        if (character == Character.Conductive)
        {
            if (upgHopRange < maxConductUpgrades) extras.Add(UpgradeType.HopRange);
            if (upgHopCount < maxConductUpgrades) extras.Add(UpgradeType.HopCount);
            if (upgChargeRate < maxConductUpgrades) extras.Add(UpgradeType.ChargeRate);
        }
        if (character == Character.Halogen)
        {
            if (upgHalogenPull < maxHalogenUpgrades) extras.Add(UpgradeType.HalogenPull);
            if (upgHalogenGrasp < maxHalogenUpgrades) extras.Add(UpgradeType.HalogenGrasp);
            if (upgHalogenSnatch < maxHalogenUpgrades) extras.Add(UpgradeType.HalogenSnatch);
        }
        if (character == Character.Alkali)
        {
            if (upgAlkaliBlast < maxAlkaliUpgrades) extras.Add(UpgradeType.AlkaliBlast);
            if (upgAlkaliRange < maxAlkaliUpgrades) extras.Add(UpgradeType.AlkaliRange);
            if (upgAlkaliReload < maxAlkaliUpgrades) extras.Add(UpgradeType.AlkaliReload);
        }
        AddTemporaryCandidates(extras);   // temporary ones, unless still at work
    }

    void RollOffer()
    {
        offerVersion++;
        OfferCandidates(out var essentials, out var extras);

        offer.Clear();
        // At least one Essential, always.
        if (essentials.Count > 0)
        {
            int k = Random.Range(0, essentials.Count);
            offer.Add(essentials[k]);
            essentials.RemoveAt(k);
        }
        // Fill the rest from both groups (what was just picked is not held back).
        while (offer.Count < upgradeChoices)
        {
            int total = essentials.Count + extras.Count;
            if (total == 0) break;
            int k = Random.Range(0, total);
            if (k < essentials.Count) { offer.Add(essentials[k]); essentials.RemoveAt(k); }
            else { k -= essentials.Count; offer.Add(extras[k]); extras.RemoveAt(k); }
        }
        // Shuffle so the guaranteed Essential isn't always the first card.
        for (int i = offer.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            UpgradeType t = offer[i]; offer[i] = offer[j]; offer[j] = t;
        }

        // Character mystery box: any pick, from the unlock level, until a character is taken.
        // Lab Probability Amplitude: every roll that misses adds +1% until one shows up (then back to base).
        mysteryIndex = -1;
        bool balance = Lab.Has(LabPerk.ProbabilityAmplitude);
        bool eligible = character == Character.None && level >= characterUnlockLevel;
        if (eligible && Random.value < characterChance + Lab.CharacterChancePerLevel * Lab.Level(LabPerk.CharacterChance)
                                       + Lab.AmplitudePerMiss * characterPity)
        {
            UpgradeType[] characters = { UpgradeType.Challenger, UpgradeType.Sluggish, UpgradeType.Spaceship, UpgradeType.Conductive,
                                     UpgradeType.Halogen, UpgradeType.Alkali, UpgradeType.Excited };
            UpgradeType gc = characters[Random.Range(0, characters.Length)];
            if (offer.Count >= upgradeChoices)
            {
                int slot = ReplaceableSlot(-1);
                if (slot >= 0) { mysteryIndex = slot; offer[slot] = gc; }
            }
            else { offer.Add(gc); mysteryIndex = offer.Count - 1; }
        }
        if (eligible) characterPity = mysteryIndex >= 0 ? 0 : balance ? characterPity + 1 : 0;

        // Rare card: replaces one normal card (never the mystery box). Each rare is once per run.
        var rares = new List<UpgradeType>();
        if (upgRegen == 0) rares.Add(UpgradeType.Regeneration);
        if (upgInsight == 0) rares.Add(UpgradeType.Insight);
        if (upgCoinRecycler == 0) rares.Add(UpgradeType.CoinRecycler);
        if (upgHealthRecycler == 0) rares.Add(UpgradeType.HealthRecycler);
        if (upgPhotoelectric == 0 && character != Character.Challenger) rares.Add(UpgradeType.Photoelectric);
        if (upgResonance == 0 && character != Character.Challenger) rares.Add(UpgradeType.Resonance);
        if (upgMutatedQuanta == 0) rares.Add(UpgradeType.MutatedQuantum);
        if (upgMutatedElectrons == 0 && character != Character.Challenger) rares.Add(UpgradeType.MutatedElectron);
        bool rareRoll = rares.Count > 0 && level >= rareUnlockLevel;
        bool rareFound = false;
        if (rareRoll && Random.value < rareChance + Lab.RareChancePerLevel * Lab.Level(LabPerk.RareChance)
                                       + Lab.AmplitudePerMiss * rarePity)
        {
            UpgradeType rare = rares[Random.Range(0, rares.Count)];
            if (offer.Count < upgradeChoices) { offer.Add(rare); rareFound = true; }
            else
            {
                int slot = ReplaceableSlot(mysteryIndex);
                if (slot >= 0) { offer[slot] = rare; rareFound = true; }
            }
        }
        if (rareRoll) rarePity = rareFound ? 0 : balance ? rarePity + 1 : 0;

        for (int i = 0; i < offer.Count; i++)
            if (i != mysteryIndex) Codex.See(Codex.Upgrade(offer[i]));
    }

    /// <summary>
    /// A random card that a special card (Character box, Rare) may replace: never 'except',
    /// and never the offer's last Essential (every pick keeps at least one). -1 if none.
    /// </summary>
    int ReplaceableSlot(int except)
    {
        int essentialCount = 0;
        foreach (var u in offer) if (IsEssential(u)) essentialCount++;
        var slots = new List<int>();
        for (int i = 0; i < offer.Count; i++)
        {
            if (i == except) continue;
            if (IsEssential(offer[i]) && essentialCount <= 1) continue;
            if (!IsEssential(offer[i]) && TierOf(offer[i]) != UpgradeTier.Normal) continue;
            slots.Add(i);
        }
        return slots.Count > 0 ? slots[Random.Range(0, slots.Count)] : -1;
    }

    /// <summary>
    /// Spends a neutrino: one more upgrade joins the current offer, for this pick only (the
    /// next pick rolls a fresh offer with the petals locked again). Returns its offer index,
    /// or -1 if no neutrino can be spent now (none left, petals not open, nothing left to offer).
    /// </summary>
    public int SpendNeutrino()
    {
        if (state != State.Upgrade || upgradeFinishing || neutrinos <= 0 || stateTime < OfferOpenTime) return -1;
        if (offer.Count >= 6) return -1;
        OfferCandidates(out var essentials, out var extras);
        var pool = new List<UpgradeType>();
        foreach (var u in essentials) if (!offer.Contains(u)) pool.Add(u);
        foreach (var u in extras) if (!offer.Contains(u)) pool.Add(u);
        if (pool.Count == 0) return -1;
        UpgradeType pick = pool[Random.Range(0, pool.Count)];
        offer.Add(pick);
        neutrinos--;
        Codex.See(Codex.Upgrade(pick));
        return offer.Count - 1;
    }

    /// <summary>Picks card 'index' of the current offer (ignored while it can't be picked yet).</summary>
    public void ChooseUpgrade(int index)
    {
        if (state != State.Upgrade || upgradeFinishing || index < 0 || index >= offer.Count || stateTime < OfferOpenTime + 0.15f) return;
        if (index == mysteryIndex && stateTime < MysteryOpenTime) return;   // still sealed

        UpgradeType picked = offer[index];
        const int cost = 1;
        switch (picked)
        {
            case UpgradeType.Heal: lives = Mathf.Min(MaxHealth, lives + StabilizerAmount); break;   // Stabilizer
            case UpgradeType.MaxHealth: upgMaxHealth++; break;   // one more slot, empty
            case UpgradeType.Speed: upgSpeed++; break;
            case UpgradeType.Torque: upgTorque++; break;
            case UpgradeType.Orbital: upgOrbitals++; break;
            case UpgradeType.BallArmor: upgBallArmor = Mathf.Min(BallArmorCap, upgBallArmor + 1); break;
            case UpgradeType.BallSize: upgBallSize = Mathf.Min(maxBallSizeUpgrades, upgBallSize + 1); break;
            case UpgradeType.PickupRange: upgPickupRange = Mathf.Min(maxPickupRangeUpgrades, upgPickupRange + 1); break;
            case UpgradeType.Repel: upgRepel = Mathf.Min(maxRepelUpgrades, upgRepel + 1); break;
            case UpgradeType.Booster: upgBooster = Mathf.Min(maxBoosterUpgrades, upgBooster + 1); break;
            case UpgradeType.Regeneration: upgRegen = 1; break;
            case UpgradeType.Insight: upgInsight = 1; break;
            case UpgradeType.CoinRecycler: upgCoinRecycler = 1; break;
            case UpgradeType.HealthRecycler: upgHealthRecycler = 1; break;
            case UpgradeType.AngularMomentum: upgSpin = Mathf.Min(maxSpinUpgrades, upgSpin + 1); break;
            case UpgradeType.GroundState: upgGroundState = Mathf.Min(maxGroundStateUpgrades, upgGroundState + 1); break;
            case UpgradeType.Photoelectric: upgPhotoelectric = 1; break;
            case UpgradeType.MutatedQuantum: upgMutatedQuanta = 1; break;
            case UpgradeType.MutatedElectron: upgMutatedElectrons = 1; break;
            case UpgradeType.ElectronShower:
            case UpgradeType.CleanVacuum:
            case UpgradeType.ConcentratedLight:
            case UpgradeType.StableField:
            case UpgradeType.NeutrinoFlux: TakeTemporary(picked); break;
            case UpgradeType.Resonance: upgResonance = 1; lives = MaxHealth; break;   // +1 max stability (see MaxHealth), all of it filled
            case UpgradeType.FireRate: upgFireRate = Mathf.Min(maxFireRateUpgrades, upgFireRate + 1); break;
            case UpgradeType.TurretRange: upgTurretRange = Mathf.Min(maxTurretRangeUpgrades, upgTurretRange + 1); break;
            case UpgradeType.Spaceship: character = Character.Spaceship; break;
            case UpgradeType.Challenger:
            {
                // One pick per level beaten so far, plus every ball / orbital upgrade, which is lost.
                int refunds = ChallengerRefunds;
                character = Character.Challenger;
                upgBallArmor = 0;
                upgBallSize = 0;
                upgOrbitals = 0;
                pendingChoices += refunds;
                refundTotal += refunds;
                break;
            }
            case UpgradeType.Sluggish: character = Character.Sluggish; break;
            case UpgradeType.Conductive:
            {
                // No Electron Binding for the Conductive: any bought is refunded as picks.
                int refunds = upgBallArmor;
                character = Character.Conductive;
                upgBallArmor = 0;
                pendingChoices += refunds;
                refundTotal += refunds;
                ResetConductivity();
                break;
            }
            case UpgradeType.HopRange: upgHopRange = Mathf.Min(maxConductUpgrades, upgHopRange + 1); break;
            case UpgradeType.HopCount: upgHopCount = Mathf.Min(maxConductUpgrades, upgHopCount + 1); break;
            case UpgradeType.ChargeRate: upgChargeRate = Mathf.Min(maxConductUpgrades, upgChargeRate + 1); break;
            case UpgradeType.Halogen: character = Character.Halogen; break;
            case UpgradeType.HalogenPull: upgHalogenPull = Mathf.Min(maxHalogenUpgrades, upgHalogenPull + 1); break;
            case UpgradeType.HalogenGrasp: upgHalogenGrasp = Mathf.Min(maxHalogenUpgrades, upgHalogenGrasp + 1); break;
            case UpgradeType.HalogenSnatch: upgHalogenSnatch = Mathf.Min(maxHalogenUpgrades, upgHalogenSnatch + 1); break;
            case UpgradeType.Alkali: character = Character.Alkali; break;
            case UpgradeType.Excited: character = Character.Excited; break;
            case UpgradeType.AlkaliBlast: upgAlkaliBlast = Mathf.Min(maxAlkaliUpgrades, upgAlkaliBlast + 1); break;
            case UpgradeType.AlkaliRange: upgAlkaliRange = Mathf.Min(maxAlkaliUpgrades, upgAlkaliRange + 1); break;
            case UpgradeType.AlkaliReload: upgAlkaliReload = Mathf.Min(maxAlkaliUpgrades, upgAlkaliReload + 1); break;
        }
        ApplyUpgrades();
        Sfx.Play(IsCharacter(picked) ? "level" : "pick");
        lastPicked = picked;
        lastPickIndex = index;
        lastPickVersion++;

        pendingChoices -= cost;
        choiceIndex += cost;
        pickNumber++;
        if (pendingChoices <= 0) upgradeFinishing = true;   // absorb it, fly home, then the next level
        else RollOffer();
        SetState(State.Upgrade);   // restarts the timeline for the next quantum (or the finish)
    }

    public static string UpgradeTitle(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Heal: return Loc.T("STABILIZER", "STABİLİZATÖR");
            case UpgradeType.MaxHealth: return Loc.T("MAX STABILITY", "AZAMİ KARARLILIK");
            case UpgradeType.Speed: return Loc.T("SPEED", "HIZ");
            case UpgradeType.Torque: return Loc.T("TORQUE", "TORK");
            case UpgradeType.Orbital: return Loc.T("NEW ORBITAL", "YENİ ORBİTAL");
            case UpgradeType.Challenger: return Loc.T("LONELY ION", "YALNIZ İYON");
            case UpgradeType.Sluggish: return Loc.T("NOBLE ATOM", "SOY ATOM");
            case UpgradeType.Spaceship: return Loc.T("RADIANT", "IŞIYAN");
            case UpgradeType.Conductive: return Loc.T("CONDUCTIVE", "İLETKEN");
            case UpgradeType.HopRange: return Loc.T("ZAP RANGE", "ŞOK MENZİLİ");
            case UpgradeType.HopCount: return Loc.T("ZAP HOPS", "ŞOK SEKMESİ");
            case UpgradeType.ChargeRate: return Loc.T("FAST CHARGE", "HIZLI ŞARJ");
            case UpgradeType.Halogen: return Loc.T("HALOGEN", "HALOJEN");
            case UpgradeType.HalogenPull: return Loc.T("STRONGER PULL", "GÜÇLÜ ÇEKİM");
            case UpgradeType.HalogenGrasp: return Loc.T("WIDER GRASP", "GENİŞ ERİŞİM");
            case UpgradeType.HalogenSnatch: return Loc.T("RADICAL SNATCH", "RADİKAL KAPMA");
            case UpgradeType.Alkali: return Loc.T("ALKALI METAL", "ALKALİ METAL");
            case UpgradeType.Excited: return Loc.T("EXCITED ATOM", "UYARILMIŞ ATOM");
            case UpgradeType.AngularMomentum: return Loc.T("ANGULAR MOMENTUM", "AÇISAL MOMENTUM");
            case UpgradeType.GroundState: return Loc.T("GROUND STATE", "TEMEL HAL");
            case UpgradeType.Photoelectric: return Loc.T("PHOTOELECTRIC EFFECT", "FOTOELEKTRİK OLAY");
            case UpgradeType.Resonance: return Loc.T("RESONANCE", "REZONANS");
            case UpgradeType.MutatedQuantum: return Loc.T("MUTATED QUANTUM", "MUTANT KUANTUM");
            case UpgradeType.MutatedElectron: return Loc.T("MUTATED ELECTRON", "MUTANT ELEKTRON");
            case UpgradeType.ElectronShower: return Loc.T("ELECTRON SHOWER", "ELEKTRON YAĞMURU");
            case UpgradeType.CleanVacuum: return Loc.T("CLEAN VACUUM", "TEMİZ VAKUM");
            case UpgradeType.ConcentratedLight: return Loc.T("CONCENTRATED LIGHT", "YOĞUN IŞIK");
            case UpgradeType.StableField: return Loc.T("STABLE FIELD", "KARARLI ALAN");
            case UpgradeType.NeutrinoFlux: return Loc.T("NEUTRINO FLUX", "NÖTRİNO AKISI");
            case UpgradeType.AlkaliBlast: return Loc.T("BIGGER BLAST", "DAHA BÜYÜK PATLAMA");
            case UpgradeType.AlkaliRange: return Loc.T("LONGER THROW", "DAHA UZUN ATIŞ");
            case UpgradeType.AlkaliReload: return Loc.T("QUICK RECOVERY", "HIZLI TOPARLANMA");
            case UpgradeType.BallSize: return Loc.T("BIGGER ELECTRONS", "DAHA BÜYÜK ELEKTRONLAR");
            case UpgradeType.PickupRange: return Loc.T("PICKUP RANGE", "TOPLAMA MENZİLİ");
            case UpgradeType.Repel: return Loc.T("REPEL", "İTME");
            case UpgradeType.Booster: return Loc.T("BOOSTER", "HIZLANDIRICI");
            case UpgradeType.Regeneration: return Loc.T("REGENERATION", "YENİLENME");
            case UpgradeType.Insight: return Loc.T("INSIGHT", "ÖNGÖRÜ");
            case UpgradeType.CoinRecycler: return Loc.T("QUANTA RECYCLER", "KUANTA DÖNÜŞTÜRÜCÜ");
            case UpgradeType.HealthRecycler: return Loc.T("STABILITY RECYCLER", "KARARLILIK DÖNÜŞTÜRÜCÜ");
            case UpgradeType.FireRate: return Loc.T("DECAY RATE", "BOZUNMA HIZI");
            case UpgradeType.TurretRange: return Loc.T("RADIATION RANGE", "RADYASYON MENZİLİ");
            default: return Loc.T("ELECTRON BINDING", "ELEKTRON BAĞI");
        }
    }

    string NobleText(bool full) =>
        Loc.T("Full shell (2, 10, 18, 36\u2026):\nunbreakable bonds\nElectron Binding up to " + sluggishMaxBallArmor,
              "Tam kabuk (2, 10, 18, 36\u2026):\nkırılmaz bağlar\nElektron Bağı en fazla " + sluggishMaxBallArmor)
        + (full ? Loc.T("\nIonizing hits and dust can't take electrons; positrons and black holes still can",
                        "\nİyonlaştırıcı darbeler ve toz elektron alamaz; pozitronlar ve kara delikler yine de alabilir") : "")
        + (Lab.Has(LabPerk.NobleLinger) ? Loc.T("\nLingers " + nobleLingerTime.ToString("0") + " s", "\n" + nobleLingerTime.ToString("0") + " sn daha sürer") : "")
        + (Lab.Has(LabPerk.NobleProclaim) ? Loc.T("\nProclamation wave", "\nİlan dalgası") : "");

    string ExcitedText() =>
        Loc.T(excitedOrbMultiplier + "\u00d7 electrons per sector", "Sektör başına " + excitedOrbMultiplier + "\u00d7 elektron")
        + (Lab.ExcitedAbility == LabPerk.NobleDash ? Loc.T("\nAbility: Electrodash", "\nYetenek: Elektro Atılım")
           : Lab.ExcitedAbility == LabPerk.NobleBlast ? Loc.T("\nAbility: Electroblast", "\nYetenek: Elektro Patlama")
           : Loc.T("\nAbilities: research in the Lab", "\nYetenekler: Laboratuvarda araştır"));

    /// <summary>The Lonely Ion's text; the card keeps it short, the Index lists everything.</summary>
    string HydrogenText(string last, bool full) =>
        Loc.T("No electrons, forever\n" + ionBaseQuanta + " quanta/sector, +1 per " + ionLevelsPerQuantum + " sectors\n+1 neutrino every sector\n",
              "Hiç elektron yok (kalıcı)\nSektör başına " + ionBaseQuanta + " kuanta, her " + ionLevelsPerQuantum + " sektörde +1\nHer sektörde +1 nötrino\n")
        + (full ? Loc.T("2× neutrino & stability finds\nEnemies scale with sector only\n",
                        "Nötrino ve kararlılık bulma şansı 2×\nDüşmanlar yalnızca sektörle güçlenir\n") : "")
        + last;

    /// <summary>Stabilizer (the old Full Stability): stability it gives back, at most (never past the max).</summary>
    const int StabilizerAmount = 3;

    /// <summary>One or two short lines; levels are shown as pips on the card (see UpgradeLevels).</summary>
    public string UpgradeDescription(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Heal: return Loc.T("Stability ", "Kararlılık ") + lives + " \u2192 " + Mathf.Min(MaxHealth, lives + StabilizerAmount);
            case UpgradeType.MaxHealth: return Loc.T("+1 empty\nstability slot", "+1 boş\nkararlılık yuvası");
            case UpgradeType.Speed:
                return Loc.Pct(speedPerUpgrade) + Loc.T(" top speed\n", " azami hız\n")
                     + Loc.Pct(thrustPerUpgrade) + Loc.T(" acceleration", " ivme");
            case UpgradeType.Orbital:
                return Loc.T("+2 electron slots", "+2 elektron yuvası");
            case UpgradeType.Torque: return Loc.T("Sharper turns\nand braking", "Daha keskin dönüşler,\ndaha güçlü fren");
            case UpgradeType.Challenger:
                return HydrogenText(Loc.T("+" + ChallengerRefunds + " picks now", "Hemen +" + ChallengerRefunds + " seçim hakkı"), false);
            case UpgradeType.Sluggish: return NobleText(false);
            case UpgradeType.Excited: return ExcitedText();
            case UpgradeType.AngularMomentum:
                return Loc.Pct(spinPerUpgrade) + Loc.T(" orbit speed\nElectrons sweep harder", " yörünge hızı\nElektronlar daha sert süpürür");
            case UpgradeType.GroundState:
                return Loc.T("Every energy level\n" + Mathf.RoundToInt(groundStatePerUpgrade * 100f) + "% closer to the core",
                             "Tüm enerji seviyeleri\nçekirdeğe %" + Mathf.RoundToInt(groundStatePerUpgrade * 100f) + " daha yakın");
            case UpgradeType.Photoelectric:
                return Loc.T("Photons may knock\nelectrons loose nearby",   // (the odds and count are kept hidden)
                             "Fotonlar yakınına\nelektron saçabilir");
            case UpgradeType.MutatedQuantum:
                return Loc.T("Some quanta are mutated:\nworth 2 instead of 1", "Bazı kuantalar mutanttır:\n1 yerine 2 değerindedir");
            case UpgradeType.MutatedElectron:
                return Loc.T("Some electrons are mutated:\ntheir bonds twice as strong", "Bazı elektronlar mutanttır:\nbağları iki kat güçlüdür");
            case UpgradeType.ElectronShower:
                return Loc.T("2x electrons on the map\nnext sector", "Sonraki sektörde\nharitada 2 kat elektron");
            case UpgradeType.CleanVacuum:
                return Loc.T("No dust or gravity wells\nfor the next 2 sectors", "Sonraki 2 sektörde\ntoz ya da çekim kuyusu yok");
            case UpgradeType.ConcentratedLight:
                return Loc.T("Half the photons needed\nnext sector", "Sonraki sektörde\nyarı kadar foton gerekir");
            case UpgradeType.StableField:
                return Loc.T("Stability pickups 4x as likely\nfor the next 3 sectors", "Sonraki 3 sektörde kararlılık\nbulma olasılığı 4 kat");
            case UpgradeType.NeutrinoFlux:
                return Loc.T("A neutrino in every sector\nfor the next 5 sectors", "Sonraki 5 sektörün her birinde\nbir nötrino");
            case UpgradeType.Resonance:
                return Loc.T("+1 max stability, all filled\nCompleting an energy level\nfills your stability",
                             "+1 azami kararlılık, tamamı dolar\nBir enerji seviyesini\ntamamlamak kararlılığı doldurur");
            case UpgradeType.Spaceship:
                return Loc.T("Inner shell becomes\n2 radiation emitters\nthat shoot enemies",
                             "İç kabuk, düşmanlara\nateş eden 2 radyasyon\nkaynağına dönüşür");
            case UpgradeType.BallSize: return Loc.Pct(ballSizePerUpgrade) + Loc.T(" electron size", " elektron boyutu");
            case UpgradeType.PickupRange: return Loc.T("Grab pickups\nfrom further away", "Parçacıkları daha\nuzaktan toplarsın");
            case UpgradeType.Repel:
                return upgRepel == 0 ? Loc.T("Getting hit blasts\nenemies & dust away", "Hasar aldığında düşmanları\nve tozları savurursun")
                                     : Loc.T("Bigger blast", "Daha büyük patlama");
            case UpgradeType.Booster:
                return upgBooster == 0 ? Loc.T("Getting hit gives\na burst of speed", "Hasar aldığında\nani bir hız kazanırsın")
                                       : Loc.T("Longer burst", "Hızlanma daha uzun sürer");
            case UpgradeType.Regeneration: return Loc.T("+1 stability\nevery sector", "Her sektörde\n+1 kararlılık");
            case UpgradeType.Insight:
                return Loc.T("See dust grains and black\nholes before they arrive", "Toz tanelerini ve kara\ndelikleri gelmeden gör");
            case UpgradeType.CoinRecycler:
                return Loc.T("Spare electrons \u2192 quanta\n" + OrbsPerRecycledCoin + " electrons = 1 quantum",
                             "Fazla elektron \u2192 kuanta\n" + OrbsPerRecycledCoin + " elektron = 1 kuantum");
            case UpgradeType.HealthRecycler:
                return Loc.T("Spare electrons \u2192 stability\n" + OrbsPerRecycledHeart + " electrons = 1 stability",
                             "Fazla elektron \u2192 kararlılık\n" + OrbsPerRecycledHeart + " elektron = 1 kararlılık");
            case UpgradeType.FireRate: return Loc.Pct(fireRatePerUpgrade) + Loc.T(" emission rate", " yayım hızı");
            case UpgradeType.TurretRange:
                return "+" + turretRangePerUpgrade.ToString("0.#") + Loc.T(" radiation range", " radyasyon menzili");
            case UpgradeType.Conductive:
                return Loc.T("Builds charge over time\nHit electrons become zaps\nNo Electron Binding",
                             "Zamanla yük biriktirir\nVurulan elektron şoka dönüşür\nElektron Bağı yok")
                     + (upgBallArmor > 0 ? Loc.T("\n+" + upgBallArmor + " picks refunded", "\n+" + upgBallArmor + " seçim iadesi") : "");
            case UpgradeType.HopRange:
                return "+" + zapRangePerUpgrade.ToString("0.#") + Loc.T(" zap range", " şok menzili");
            case UpgradeType.HopCount: return Loc.T("+1 zap hop", "+1 şok sekmesi");
            case UpgradeType.ChargeRate:
                return "−" + conductTickPerUpgrade.ToString("0.#") + Loc.T(" s per charge", " sn şarj süresi");
            case UpgradeType.Halogen:
                return Loc.T("At 9, 17, 35, 53\u2026 electrons:\nElectrons drift to you\n2\u00d7 electron reach\nTouching radicals lose theirs",
                             "9, 17, 35, 53\u2026 elektronda:\nElektronlar sana sürüklenir\n2\u00d7 elektron menzili\nDokunan radikal elektronunu kaybeder");
            case UpgradeType.HalogenPull: return Loc.Pct(halogenPullPerUpgrade) + Loc.T(" electron drift", " elektron sürüklenmesi");
            case UpgradeType.HalogenGrasp:
                return "+" + halogenGraspPerUpgrade.ToString("0.#") + Loc.T(" electron reach", " elektron menzili");
            case UpgradeType.HalogenSnatch: return Loc.T("Steal radicals\nfrom further away", "Radikalleri daha\nuzaktan kap");
            case UpgradeType.Alkali:
                return Loc.T("At 3, 11, 19, 37\u2026 electrons:\nThrow your outer electron\nIt explodes and comes back",
                             "3, 11, 19, 37\u2026 elektronda:\nDış elektronunu fırlat\nPatlar ve geri döner");
            case UpgradeType.AlkaliBlast:
                return "+" + alkaliBlastPerUpgrade.ToString("0.#") + Loc.T(" blast radius", " patlama yarıçapı");
            case UpgradeType.AlkaliRange:
                return Loc.T("Throw it further", "Daha uzağa fırlat");   // (how much further isn't shown)
            case UpgradeType.AlkaliReload:
                return "\u2212" + alkaliCooldownPerUpgrade.ToString("0.#") + Loc.T(" s throw cooldown", " sn atış bekleme süresi");
            default: return Loc.T("Electrons survive\n+1 more hit", "Elektronlar bir darbeye\ndaha dayanır");
        }
    }

    /// <summary>Description for the Index (general, not about the current run).</summary>
    public string IndexDescription(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Heal: return Loc.T("Restores up to " + StabilizerAmount + "\nstability", "En fazla " + StabilizerAmount + "\nkararlılık doldurur");
            case UpgradeType.Orbital:
                return Loc.T("+2 electron slots\nFill an energy level with electrons: +" + coinsPerExtraShell + " quanta per sector",
                             "+2 elektron yuvası\nBir enerji seviyesini elektronla doldur: sektör başına +" + coinsPerExtraShell + " kuanta");
            case UpgradeType.Repel: return Loc.T("Getting hit blasts\nenemies & dust away", "Hasar aldığında düşmanları\nve tozları savurursun");
            case UpgradeType.Booster: return Loc.T("Getting hit gives\na burst of speed", "Hasar aldığında\nani bir hız kazanırsın");
            case UpgradeType.Challenger: return HydrogenText(Loc.T("Earlier picks refunded", "Önceki seçimlerin iade edilir"), true);
            case UpgradeType.Sluggish: return NobleText(true);
            default: return UpgradeDescription(u);
        }
    }

    /// <summary>How many of this upgrade the run owns (characters: 1 if it is the run's character).</summary>
    public int OwnedCount(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.MaxHealth: return upgMaxHealth;
            case UpgradeType.Speed: return upgSpeed;
            case UpgradeType.Torque: return upgTorque;
            case UpgradeType.Orbital: return character == Character.Challenger ? 0 : upgOrbitals;
            case UpgradeType.BallArmor: return character == Character.Challenger ? 0 : upgBallArmor;
            case UpgradeType.BallSize: return character == Character.Challenger ? 0 : upgBallSize;
            case UpgradeType.PickupRange: return upgPickupRange;
            case UpgradeType.Repel: return upgRepel;
            case UpgradeType.Booster: return upgBooster;
            case UpgradeType.Regeneration: return upgRegen;
            case UpgradeType.FireRate: return upgFireRate;
            case UpgradeType.TurretRange: return upgTurretRange;
            case UpgradeType.Insight: return upgInsight;
            case UpgradeType.CoinRecycler: return upgCoinRecycler;
            case UpgradeType.HealthRecycler: return upgHealthRecycler;
            case UpgradeType.Challenger: return character == Character.Challenger ? 1 : 0;
            case UpgradeType.Sluggish: return character == Character.Sluggish ? 1 : 0;
            case UpgradeType.Spaceship: return character == Character.Spaceship ? 1 : 0;
            case UpgradeType.Conductive: return character == Character.Conductive ? 1 : 0;
            case UpgradeType.HopRange: return upgHopRange;
            case UpgradeType.HopCount: return upgHopCount;
            case UpgradeType.ChargeRate: return upgChargeRate;
            case UpgradeType.Halogen: return character == Character.Halogen ? 1 : 0;
            case UpgradeType.HalogenPull: return upgHalogenPull;
            case UpgradeType.HalogenGrasp: return upgHalogenGrasp;
            case UpgradeType.HalogenSnatch: return upgHalogenSnatch;
            case UpgradeType.Alkali: return character == Character.Alkali ? 1 : 0;
            case UpgradeType.Excited: return character == Character.Excited ? 1 : 0;
            case UpgradeType.AngularMomentum: return upgSpin;
            case UpgradeType.GroundState: return upgGroundState;
            case UpgradeType.Photoelectric: return upgPhotoelectric;
            case UpgradeType.MutatedQuantum: return upgMutatedQuanta;
            case UpgradeType.MutatedElectron: return upgMutatedElectrons;
            case UpgradeType.Resonance: return upgResonance;
            case UpgradeType.AlkaliBlast: return upgAlkaliBlast;
            case UpgradeType.AlkaliRange: return upgAlkaliRange;
            case UpgradeType.AlkaliReload: return upgAlkaliReload;
            default: return 0;
        }
    }

    /// <summary>
    /// For upgrades bought repeatedly: how many are owned and the most allowed (-1 = no limit).
    /// False for one-off cards (repair, rares, characters).
    /// </summary>
    public bool UpgradeLevels(UpgradeType u, out int owned, out int cap)
    {
        owned = OwnedCount(u);
        switch (u)
        {
            case UpgradeType.MaxHealth: cap = -1; return true;
            case UpgradeType.Speed:
            case UpgradeType.Torque: cap = -1; return true;
            case UpgradeType.Orbital:
            {
                // Pips = the orbitals of the shell the next one goes into (filled = already open).
                int[] caps = ShellLayoutFor(upgOrbitals);
                int s = caps.Length - 1;
                int full = Elements.ShellSize(s);
                if (caps[s] >= full) { s++; full = Elements.ShellSize(s); owned = 0; }
                else owned = caps[s] / 2;
                cap = full / 2;
                return true;
            }
            case UpgradeType.BallArmor: cap = BallArmorCap; return true;
            case UpgradeType.BallSize: cap = maxBallSizeUpgrades; return true;
            case UpgradeType.AngularMomentum: cap = maxSpinUpgrades; return true;
            case UpgradeType.GroundState: cap = maxGroundStateUpgrades; return true;
            case UpgradeType.PickupRange: cap = maxPickupRangeUpgrades; return true;
            case UpgradeType.Repel: cap = maxRepelUpgrades; return true;
            case UpgradeType.Booster: cap = maxBoosterUpgrades; return true;
            case UpgradeType.FireRate: cap = maxFireRateUpgrades; return true;
            case UpgradeType.TurretRange: cap = maxTurretRangeUpgrades; return true;
            case UpgradeType.HopRange:
            case UpgradeType.HopCount:
            case UpgradeType.ChargeRate: cap = maxConductUpgrades; return true;
            case UpgradeType.HalogenPull:
            case UpgradeType.HalogenGrasp:
            case UpgradeType.HalogenSnatch: cap = maxHalogenUpgrades; return true;
            case UpgradeType.AlkaliBlast:
            case UpgradeType.AlkaliRange:
            case UpgradeType.AlkaliReload: cap = maxAlkaliUpgrades; return true;
            default: cap = 0; return false;
        }
    }

    public static Color UpgradeColor(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Heal:
            case UpgradeType.MaxHealth: return Pickup.HeartColor;
            case UpgradeType.Speed: return new Color(0.5f, 1f, 0.6f);
            case UpgradeType.Orbital: return new Color(0.4f, 0.85f, 1f);
            case UpgradeType.Torque: return new Color(0.75f, 0.6f, 1f);
            case UpgradeType.Challenger: return new Color(1f, 0.3f, 0.3f);
            case UpgradeType.Sluggish: return PendulumController.NobleGold;
            case UpgradeType.BallSize: return new Color(0.35f, 0.7f, 1f);
            case UpgradeType.PickupRange: return Pickup.Gold;
            case UpgradeType.Repel: return new Color(0.75f, 0.9f, 1f);
            case UpgradeType.Booster: return new Color(1f, 0.42f, 0.2f);
            case UpgradeType.Regeneration: return Pickup.HeartColor;
            case UpgradeType.Insight: return new Color(0.7f, 0.55f, 1f);
            case UpgradeType.CoinRecycler: return Pickup.CoinColor;
            case UpgradeType.HealthRecycler: return new Color(1f, 0.5f, 0.62f);
            case UpgradeType.Spaceship: return new Color(0.8f, 1f, 0.35f);
            case UpgradeType.FireRate: return new Color(1f, 0.5f, 0.45f);
            case UpgradeType.TurretRange: return new Color(0.55f, 1f, 0.85f);
            case UpgradeType.Conductive: return ConductiveColor;
            case UpgradeType.HopRange: return new Color(0.6f, 0.95f, 1f);
            case UpgradeType.HopCount: return new Color(1f, 0.78f, 0.4f);
            case UpgradeType.ChargeRate: return new Color(1f, 0.95f, 0.65f);
            case UpgradeType.Halogen: return HalogenColor;
            case UpgradeType.HalogenPull: return new Color(0.55f, 1f, 0.55f);
            case UpgradeType.HalogenGrasp: return Pickup.Gold;
            case UpgradeType.HalogenSnatch: return new Color(1f, 0.55f, 0.35f);
            case UpgradeType.Alkali: return AlkaliColor;
            case UpgradeType.Excited: return ExcitedColor;
            case UpgradeType.AngularMomentum: return new Color(0.45f, 0.9f, 1f);
            case UpgradeType.GroundState: return new Color(0.6f, 0.7f, 1f);
            case UpgradeType.Photoelectric: return new Color(1f, 0.95f, 0.55f);
            case UpgradeType.Resonance: return new Color(1f, 0.6f, 0.85f);
            case UpgradeType.MutatedQuantum:
            case UpgradeType.MutatedElectron: return MutantGreen;
            case UpgradeType.ElectronShower: return Pickup.OrbColor;
            case UpgradeType.CleanVacuum: return new Color(0.72f, 0.86f, 1f);
            case UpgradeType.ConcentratedLight: return Pickup.Gold;
            case UpgradeType.StableField: return Pickup.HeartColor;
            case UpgradeType.NeutrinoFlux: return Pickup.NeutrinoColor;
            case UpgradeType.AlkaliBlast: return new Color(1f, 0.45f, 0.3f);
            case UpgradeType.AlkaliRange: return new Color(1f, 0.8f, 0.45f);
            case UpgradeType.AlkaliReload: return new Color(1f, 0.88f, 0.55f);
            default: return Pickup.OrbColor;
        }
    }
}

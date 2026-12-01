using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>GameUI (partial): the Lab's perk names, descriptions, icons and colors.</summary>
public partial class GameUI
{
    // ---------------------------------------------------------------- texts

    static string PerkName(LabPerk p)
    {
        switch (p)
        {
            case LabPerk.Stability: return Loc.T("REINFORCED CORE", "GÜÇLENDİRİLMİŞ ÇEKİRDEK");
            case LabPerk.StartOrbital: return Loc.T("PRIMED ORBITAL", "HAZIR ORBİTAL");
            case LabPerk.StartNeutrino: return Loc.T("NEUTRINO STOCK", "NÖTRİNO STOKU");
            case LabPerk.SecondWind: return Loc.T("SECOND WIND", "İKİNCİ NEFES");
            case LabPerk.Research: return Loc.T("DATA ANALYSIS", "VERİ ANALİZİ");
            case LabPerk.ExtraElectrons: return Loc.T("ELECTRON SOURCE", "ELEKTRON KAYNAĞI");
            case LabPerk.StabilityPickup: return Loc.T("STABILIZERS", "DENGELEYİCİLER");
            case LabPerk.NeutrinoPickup: return Loc.T("NEUTRINO DETECTOR", "NÖTRİNO DEDEKTÖRÜ");
            case LabPerk.RareChance: return Loc.T("RARE FINDS", "NADİR BULGULAR");
            case LabPerk.CharacterChance: return Loc.T("MUTATIONS", "MUTASYONLAR");
            case LabPerk.ProbabilityAmplitude: return Loc.T("PROBABILITY AMPLITUDE", "OLASILIK GENLİĞİ");
            case LabPerk.IonQuanta: return Loc.T("SURPLUS CHARGE", "FAZLA YÜK");
            case LabPerk.IonNeutrino: return Loc.T("GHOST TRAIL", "HAYALET İZİ");
            case LabPerk.NobleDash: return Loc.T("ELECTRODASH", "ELEKTRO ATILIM");
            case LabPerk.NobleBlast: return Loc.T("ELECTROBLAST", "ELEKTRO PATLAMA");
            case LabPerk.NobleLinger: return Loc.T("LINGERING NOBILITY", "KALICI SOYLULUK");
            case LabPerk.NobleProclaim: return Loc.T("PROCLAMATION OF NOBILITY", "SOYLULUK İLANI");
            case LabPerk.RadiantSides: return Loc.T("CRITICAL MASS", "KRİTİK KÜTLE");   // (was Decay on All Sides: saved under that name)
            case LabPerk.RadiantWaves: return Loc.T("DECAY WAVES", "BOZUNMA DALGALARI");
            case LabPerk.ConductSuper: return Loc.T("SUPERCONDUCTOR", "SÜPERİLETKEN");
            case LabPerk.ConductPlating: return Loc.T("ELECTROPLATING", "ELEKTROKAPLAMA");
            case LabPerk.HalogenReactivity: return Loc.T("INCREASED REACTIVITY", "YÜKSEK REAKTİVİTE");
            case LabPerk.HalogenElectronegativity: return Loc.T("ELECTRONEGATIVITY", "ELEKTRONEGATİFLİK");
            case LabPerk.AlkaliViolent: return Loc.T("VIOLENT REACTION", "ŞİDDETLİ TEPKİME");
            case LabPerk.AlkaliBoomerang: return Loc.T("BOOMERANG", "BUMERANG");
            default: return GameManager.UpgradeTitle(GameManager.CharacterCard(Lab.CharacterOf(p)));
        }
    }

    /// <summary>The character a character upgrade belongs to (None for the rest of the Lab).</summary>
    static GameManager.Character UpgradeOwner(LabPerk p)
    {
        switch (p)
        {
            case LabPerk.IonQuanta:
            case LabPerk.IonNeutrino: return GameManager.Character.Challenger;
            case LabPerk.NobleDash:
            case LabPerk.NobleBlast: return GameManager.Character.Excited;
            case LabPerk.NobleLinger:
            case LabPerk.NobleProclaim: return GameManager.Character.Sluggish;
            case LabPerk.RadiantSides:
            case LabPerk.RadiantWaves: return GameManager.Character.Spaceship;
            case LabPerk.ConductSuper:
            case LabPerk.ConductPlating: return GameManager.Character.Conductive;
            case LabPerk.HalogenReactivity:
            case LabPerk.HalogenElectronegativity: return GameManager.Character.Halogen;
            case LabPerk.AlkaliViolent:
            case LabPerk.AlkaliBoomerang: return GameManager.Character.Alkali;
            default: return GameManager.Character.None;
        }
    }

    static string PerkBody(LabPerk p)
    {
        switch (p)
        {
            case LabPerk.Stability: return Loc.T("Start runs with +1 max stability.", "Oyuna +1 azami kararlılıkla başla.");
            case LabPerk.StartOrbital: return Loc.T("Start runs with a New Orbital.", "Oyuna bir Yeni Orbitalle başla.");
            case LabPerk.StartNeutrino: return Loc.T("Start runs with +1 neutrino.", "Oyuna +1 nötrinoyla başla.");
            case LabPerk.SecondWind: return Loc.T("Survive one fatal hit per run.", "Her oyunda bir kez ölümcül bir darbeden kurtul.");
            case LabPerk.Research: return Loc.T("+10% data from every run.", "Her oyundan %10 daha fazla veri.");
            case LabPerk.ExtraElectrons: return Loc.T("+1 electron on the map every sector.", "Her sektörde haritada +1 elektron.");
            case LabPerk.StabilityPickup: return Loc.T("A stability point may be waiting when you start a sector hurt.", "Sektöre hasarlı başlarsan seni bir kararlılık bekleyebilir.");
            case LabPerk.NeutrinoPickup: return Loc.T("Neutrinos turn up more often.", "Nötrinolar daha sık ortaya çıkar.");
            case LabPerk.RareChance: return Loc.T("+1% rare upgrade chance (base 5%).", "+%1 nadir güçlendirme şansı (temel %5).");
            case LabPerk.CharacterChance: return Loc.T("+1% character box chance (base 5%).", "+%1 karakter kutusu şansı (temel %5).");
            case LabPerk.ProbabilityAmplitude: return Loc.T("Every pick without a rare card or character box adds +1% to that chance, until one shows up.",
                                                   "Nadir kart ya da karakter kutusu çıkmayan her seçim o şansa +%1 ekler; biri çıkınca sıfırlanır.");
            case LabPerk.IonQuanta: return Loc.T("Lonely Ion: +1 quantum every sector.", "Yalnız İyon: her sektörde +1 kuantum.");
            case LabPerk.IonNeutrino: return Loc.T("Lonely Ion: a neutrino every sector.", "Yalnız İyon: her sektörde bir nötrino.");
            case LabPerk.NobleDash: return Loc.T("Burn an electron: dash, untouchable. 4s.", "Bir elektron harca: dokunulmaz hâlde atıl. 4 sn.");
            case LabPerk.NobleBlast: return Loc.T("Burn an electron: a ray that vaporizes enemies. 10s.", "Bir elektron harca: düşmanları buharlaştıran bir ışın. 10 sn.");
            case LabPerk.NobleLinger: return Loc.T("Noble Atom: unbreakable bonds last 5s after the full shell is lost.", "Soy Atom: tam kabuk bozulunca kırılmaz bağlar 5 sn daha sürer.");
            case LabPerk.NobleProclaim: return Loc.T("Noble Atom: reaching a full shell sends out a huge wave that clears enemies. 10s.", "Soy Atom: tam kabuğa ulaşınca düşmanları temizleyen dev bir dalga yayar. 10 sn.");
            case LabPerk.RadiantSides: return Loc.T("Radiant: every 5th shot is heavy and bursts, hitting every enemy near where it lands.",
                                                    "Işıyan: her 5. atış ağırdır; isabet ettiği yerde patlar ve yakındaki tüm düşmanlara çarpar.");
            case LabPerk.RadiantWaves: return Loc.T("Radiant: piercing decay waves.", "Işıyan: delip geçen bozunma dalgaları.");
            case LabPerk.ConductSuper: return Loc.T("Conductive: every sector starts fully charged.", "İletken: her sektöre tam yüklü başlar.");
            case LabPerk.ConductPlating: return Loc.T("Conductive: enemies destroyed by zaps sometimes drop an electron.",
                                                      "İletken: şokla yok edilen düşmanlar bazen elektron düşürür.");
            case LabPerk.HalogenReactivity: return Loc.T("Halogen: its power also works one electron short of a halogen.",
                                                         "Halojen: gücü, halojen olmana bir elektron kala da çalışır.");
            case LabPerk.HalogenElectronegativity: return Loc.T("Halogen: while its power is on, every electron survives one extra hit (renewed each time it comes on).",
                                                                "Halojen: gücü açıkken her elektron bir darbeye daha dayanır (her açılışta yenilenir).");
            case LabPerk.AlkaliViolent: return Loc.T("Alkali Metal: the blast leaves a fire for 1s that destroys enemies entering it.",
                                                     "Alkali Metal: patlama 1 sn boyunca içine giren düşmanları yok eden bir ateş bırakır.");
            case LabPerk.AlkaliBoomerang: return Loc.T("Alkali Metal: the electron destroys enemies on its way back too.",
                                                       "Alkali Metal: elektron dönüş yolunda da düşmanları yok eder.");
            default: return Loc.T("Start any run as " + PerkName(p) + ".", "Oyuna " + PerkName(p) + " olarak başla.");
        }
    }

    static Sprite PerkIcon(LabPerk p)
    {
        switch (p)
        {
            case LabPerk.Stability:
            case LabPerk.StabilityPickup: return ProcSprites.Stability;
            case LabPerk.StartOrbital:
            case LabPerk.ExtraElectrons: return ProcSprites.Electron;
            case LabPerk.StartNeutrino:
            case LabPerk.NeutrinoPickup: return ProcSprites.Neutrino;
            case LabPerk.SecondWind: return ProcSprites.Ring;
            case LabPerk.Research: return ProcSprites.DataChip;
            case LabPerk.RareChance: return ProcSprites.Star;
            case LabPerk.CharacterChance: return ProcSprites.Quanta;
            case LabPerk.ProbabilityAmplitude: return ProcSprites.Ring;
            case LabPerk.IonQuanta: return ProcSprites.Quanta;
            case LabPerk.IonNeutrino: return ProcSprites.Neutrino;
            case LabPerk.NobleDash: return ProcSprites.Arrow;
            case LabPerk.NobleBlast: return ProcSprites.Gamma;
            case LabPerk.NobleLinger: return ProcSprites.Lock;
            case LabPerk.NobleProclaim: return ProcSprites.Ring;
            case LabPerk.RadiantSides: return ProcSprites.Trefoil;
            case LabPerk.RadiantWaves: return ProcSprites.Ring;
            case LabPerk.ConductSuper: return ProcSprites.Bolt;
            case LabPerk.ConductPlating: return ProcSprites.Electron;
            case LabPerk.HalogenReactivity: return ProcSprites.Spiky;      // reactive
            case LabPerk.HalogenElectronegativity: return ProcSprites.Link;   // a bond held fast
            case LabPerk.AlkaliViolent: return ProcSprites.Ring;
            case LabPerk.AlkaliBoomerang: return ProcSprites.Arrow;
            default: return IconFor(GameManager.CharacterCard(Lab.CharacterOf(p)));
        }
    }

    static Color PerkColor(LabPerk p)
    {
        switch (p)
        {
            case LabPerk.Stability:
            case LabPerk.StabilityPickup: return Pickup.HeartColor;
            case LabPerk.StartOrbital:
            case LabPerk.ExtraElectrons: return Pickup.OrbColor;
            case LabPerk.StartNeutrino:
            case LabPerk.NeutrinoPickup: return Pickup.NeutrinoColor;
            case LabPerk.SecondWind: return Color.white;
            case LabPerk.Research: return Lab.DataColor;
            case LabPerk.RareChance: return new Color(0.85f, 0.65f, 1f);
            case LabPerk.CharacterChance: return CardGold;
            case LabPerk.ProbabilityAmplitude: return new Color(0.62f, 0.72f, 1f);
            default:
                GameManager.Character owner = UpgradeOwner(p);
                return GameManager.UpgradeColor(GameManager.CharacterCard(owner != GameManager.Character.None ? owner : Lab.CharacterOf(p)));
        }
    }
}

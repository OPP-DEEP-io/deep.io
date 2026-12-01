# Iterator, Composite ir Proxy žaidime „deep.io“

Diagramose „prieš“ parodyta projekto versija `bd9face`. Kiekviena SVG diagrama yra atskiras vektorinis paveikslas, kurį galima įterpti į ataskaitą. Tuščiaviduris trikampis žymi paveldėjimą arba, kai linija punktyrinė, sąsajos realizavimą. Juodas rombas žymi kompoziciją.

## Iterator · tankų paieška ir prisijungimų apdorojimas

**Problemos aprašymas**

Serveriui reikia gauti po vieną tanką sprendžiant tris užduotis. Lyderių lentelei reikia visų arenos tankų, konsolė turi atpažinti botų valdomus tankus, o žaidimo ciklas turi priimti eilėje laukiančius žaidėjus. Kiekvienu atveju tankai pasiekiami per kitokią duomenų struktūrą.

**Trūkumai**

- `GameWorld` turėjo žinoti visas tris prieigos taisykles. Iš objektų žodyno reikėjo atrinkti `Tank`, iš botų sąrašo paimti `BotBrain.Tank`, o iš prisijungimų eilės tanką išimti per `TryDequeue()`.
- Tankų atranka iš arenos žodyno kartojosi kuriant lyderių lentelę ir pateikiant tankų sąrašą konsolei.

**Sprendimas**

Pritaikytas **Iterator** šablonas. Trys klasės paveldi `TankSource` ir realizuoja `GetEnumerator()`. Kiekviena klasė pati pereina savo duomenų struktūrą ir per `yield return` pateikia po vieną tanką. Visais trimis atvejais kviečiantysis gali naudoti tą pačią `IEnumerator<Tank>` sąsają.

| Klasė | Duomenų struktūra | Kaip parenkamas kitas tankas |
|---|---|---|
| `ArenaTanks` | `Dictionary<int, Entity>` | Pereina žodyno reikšmes, praleidžia kulkas bei figūras ir pateikia kitą rastą tanką. |
| `BotTanks` | `List<BotBrain>` | Pagal indeksą paima kitą valdiklį ir pateikia jo valdomą tanką. |
| `PendingTankJoins` | `ConcurrentQueue<Tank>` | Iš eilės išima ir pateikia seniausiai prisijungimo laukiantį tanką. |

**Kaip tai veikia**

1. `GameWorld.DrainJoins()` gauna prisijungimų eilės iteratorių. Vien `GetEnumerator()` iškvietimas eilės nepakeičia.
2. Iškvietus `MoveNext()`, iteratorius bando išimti pirmą tanką. Jei pavyksta, `yield return` sustabdo ciklą, o tankas tampa pasiekiamas per `Current`.
3. Serveris įtraukia tanką į areną, susieja jį su žaidėjo ryšiu ir paskelbia prisijungimo įvykį. Tik tuomet prašo kito tanko. Tuščioje eilėje `MoveNext()` grąžina `false`.

**Kodo ištrauka.** Prisijungimų eilės iteratorius ir jį naudojantis žaidimo ciklas.

```csharp
// PendingTankJoins.GetEnumerator()
while (_queue.TryDequeue(out var tank))
    yield return tank;
```

```csharp
// GameWorld.DrainJoins()
using var joins = _pendingJoins.GetEnumerator();
while (joins.MoveNext())
{
    Tank tank = joins.Current;
    Add(tank);
    _connectionToTank[tank.ConnectionId] = tank.Id;
    _eventBus.Notify(new PlayerJoinedEvent(tank));
}
```

**Rezultatas**

Trys klasės leidžia vienodai žingsniuoti per žodyną, sąrašą ir eilę. Arenos ir botų tankus galima skaityti pakartotinai. Prisijungimų eilėje kiekvienas paimtas tankas apdorojamas vieną kartą. Jei eilėje laukia du žaidėjai ir po pirmojo sustojama, antrasis lieka laukti. Šį atvejį parodo `dotnet run --project DeepIo.Server -c Release -- --patterns-demo`.

![Iterator prieš pakeitimą](uml/iterator-before.svg)

![Iterator po pakeitimo](uml/iterator-after.svg)

## Composite · žaidimo sąsajos komponentų medis

**Problemos aprašymas**

Žaidimo sąsajoje vienu metu gali būti matomi konsolės langas ir pranešimas apie sunaikintą tanką. Konsolė turi priimti įvestį ir būti nupiešta virš pranešimo. Reikėjo šiuos elementus valdyti kaip grupę ir išlaikyti jų apdorojimo tvarką.

**Trūkumai**

- `GameplayHudMediator.Update()` atskirai kvietė penkių komponentų atnaujinimo metodus. `Draw()` turėjo atskirą dviejų piešiamų komponentų kvietimų seką.
- Konsolė ir pranešimas buvo saugomi kaip atskiri komponentai. Norint abu atnaujinti arba nupiešti vienu kvietimu, trūko objekto, kuris atstovautų jų grupei.

**Sprendimas**

Pritaikytas **Composite** šablonas. Bendra abstrakčioji klasė `HudComponent` apibrėžia `Update()` ir `Draw()`. Pavieniai elementai, pavyzdžiui, `ConsolePanel`, yra medžio lapai. `HudGroup` taip pat paveldi `HudComponent`, tačiau saugo vaikų sąrašą. Todėl grupėje gali būti ir lapų, ir kitų grupių.

**Kaip tai veikia**

1. Mediatorius sukuria perdangų grupę. Pirmiausia į ją įdeda konsolę, tada pranešimą apie sunaikintą tanką. Visą grupę įdeda į šakninį komponentą `_root`.
2. Per kiekvieną kadrą mediatorius iškviečia `_root.Update(frame)`. Grupės perduoda kvietimą vaikams pridėjimo tvarka, todėl perdangų grupėje pirmiausia atnaujinama konsolė.
3. Piešiant iškviečiamas `_root.Draw(backend)`. Grupės vaikus apeina atvirkštine tvarka, todėl pirmiausia nupiešiamas pranešimas, o virš jo – konsolė.

**Kodo ištrauka.** Mediatorius į tą pačią šakninę grupę prideda pavienius komponentus ir visą perdangų grupę.

```csharp
var overlays = new HudGroup(this);
overlays.Add(ConsolePanel);
overlays.Add(DeathOverlay);
_root = new HudGroup(this);
_root.Add(LeaveHotkey);
_root.Add(overlays);
_root.Add(UpgradeHotkeys);
_root.Add(TankInput);
```

**Rezultatas**

Vienas kvietimas šakniai atnaujina arba nupiešia visą medį. Įdėjus naują lapą į grupę, jis įtraukiamas į abu perėjimus. Mediatorius ir toliau koordinuoja įvykius, pavyzdžiui, sustabdo tanko valdymą atidarius konsolę.

**Realizacijos pakeitimas gynimo metu.** Saugiajame variante metodą `Add(child)` turi tik `HudGroup`. Bandymą pridėti vaiką prie `ConsolePanel` aptinka kompiliatorius. Įjungus `TRANSPARENT_HUD`, metodas tampa prieinamas per bendrąjį `HudComponent` tipą. Šiame skaidriajame variante grupė vaiką prideda, o lapas vykdymo metu išmeta `NotSupportedException`. Abi realizacijas galima pademonstruoti iš projekto šakninio katalogo.

```powershell
dotnet run --project DeepIo.Client -c Release -- --hud-demo
dotnet build DeepIo.Client -c Release -p:DefineConstants=TRANSPARENT_HUD
dotnet DeepIo.Client/bin/Release/net10.0/DeepIo.Client.dll --hud-demo
```

**Skirtumas nuo Decorator.** `HudGroup` gali turėti kelis vaikus ir kiekvienam perduoda tą pačią piešimo operaciją. Projekte naudojamas dekoratorius `ArmoredChassis` apgaubia vieną `IChassis` objektą ir jo `MaxHp` padidina 20 %. Pirmuoju atveju vienu kvietimu valdoma komponentų grupė, antruoju pakeičiama vienos važiuoklės savybė.

![Composite prieš pakeitimą](uml/composite-before.svg)

![Composite po pakeitimo. ConsolePanel atstovauja lapams.](uml/composite-after.svg)

## Proxy · botų prototipų kūrimas ir kopijavimas

**Problemos aprašymas**

Serveris kuria botus kopijuodamas pasirinkto tanko tipo prototipą. `TankPrototypeRegistry` iš anksto sukurdavo visų trijų tipų prototipus, nors pirmam botui reikia tik vieno. Reikėjo leisti atidėti prototipo kūrimą ir parodyti, kaip toje pačioje vietoje galima kontroliuoti arba skaičiuoti kopijavimo operacijas.

**Trūkumai**

- Registro konstruktorius skirdavo laiką ir atmintį visiems prototipams dar prieš paaiškėjant, kurių tipų botai bus kuriami.
- Tiesioginis `Tank.Clone()` kvietimas leidžia prašyti ir negiliosios kopijos. Tokia kopija dalijasi keičiamais įgūdžių duomenimis su prototipu. Įprastas `Spawn()` naudoja giliąją kopiją, tačiau pati sąsaja leidžia pasirinkti abu būdus.
- Tiesiogiai kopijuojant nebuvo registruojama, kiek kartų sėkmingai nukopijuotas konkretus prototipas.

**Sprendimas**

Pritaikytas **Proxy** šablonas. Tikrasis `Tank` ir jo tarpininkai realizuoja tą pačią `IPrototype<Tank>` sąsają. Registras saugo šios sąsajos nuorodą, todėl `Spawn()` kiekvienu režimu kviečia tą patį `Clone()` metodą.

**Kaip tai veikia**

1. Numatytuoju `Delayed` režimu registras kiekvienam tanko tipui sukuria po `LazyTankPrototype`. Tarpininkas gauna funkciją, kuri prireikus sukurs tikrąjį prototipą.
2. Kuriant pirmą to tipo botą, `Spawn()` kviečia `prototype.Clone()`. Pirmoji prieiga prie `_template.Value` sukuria prototipą, o tarpininkas grąžina jo giliąją kopiją.
3. Kuriant kitą to paties tipo botą, naudojamas jau išsaugotas prototipas. Registras kiekvienai kopijai suteikia atskirą identifikatorių, vardą ir pradinę poziciją.

**Kodo ištrauka.** Tarpininkas atideda kūrimą iki pirmos prieigos prie `Value`. Žemiau matyti vieta, kurioje registras jį iškviečia.

```csharp
internal sealed class LazyTankPrototype(Func<Tank> create) : IPrototype<Tank>
{
    private readonly Lazy<Tank> _template = new(create);

    public Tank Clone(CopyDepth depth = CopyDepth.Deep) => _template.Value.Clone(depth);
}
```

```csharp
// TankPrototypeRegistry.Spawn()
IPrototype<Tank> prototype = _prototypes.GetValueOrDefault(archetype)
    ?? _prototypes[TankArchetype.Basic];
Tank copy = prototype.Clone();
```

**Rezultatas**

Atidėjus kūrimą, šiame matavime nenaudojamo registro konstravimo laikas sutrumpėjo nuo **460 iki 182 ns**, o išlaikoma atmintis sumažėjo nuo **1 776 iki 848 B**. Panaudojus visus tris tankų tipus, atidėto kūrimo registras užėmė **192 B daugiau** už tiesioginį variantą. Visų režimų greitaveikos ir atminties rezultatai pateikti toliau.

**Realizacijos pakeitimas gynimo metu.** Viešajame `TankPrototypeRegistry` konstruktoriuje pakeičiama `PrototypeMode.Delayed` reikšmė. Komanda `dotnet run --project DeepIo.Server -c Release -- --patterns-demo` patikrina visų trijų tarpininkų elgesį.

| Režimas | Ką parodo gynimo metu |
|---|---|
| `Direct` | Registras saugo tikruosius prototipus. Šis režimas naudojamas kaip matavimų atskaitos taškas. |
| `Delayed` | Du to paties tipo kopijavimo kvietimai sukuria vieną prototipą ir dvi atskiras tankų kopijas. |
| `Protected` | Tiesioginis `Clone(CopyDepth.Shallow)` kvietimas atmetamas, o `Clone(CopyDepth.Deep)` leidžiamas. |
| `Counted` | Po kiekvieno sėkmingo kopijavimo padidinama konkretaus tarpininko `Copies` reikšmė. |

![Proxy prieš pakeitimą](uml/proxy-before.svg)

![Proxy po pakeitimo](uml/proxy-after.svg)

### Greitaveika ir atminties naudojimas

Matuota „Windows x64“ aplinkoje su .NET 10.0.12 ir `Release` konfigūracija, išjungus pakopinį kompiliavimą ir naudojant darbo stoties šiukšlių surinkimo režimą. Kiekvienam scenarijui atlikta 2 000 apšilimo operacijų ir septynios matuojamos serijos po 2 000 operacijų. Lentelėje pateikta serijų mediana vienai operacijai. Laikas matuotas su `Stopwatch`, o naujai išskirti baitai – su `GC.GetAllocatedBytesForCurrentThread()`. Visais atvejais naudotas tas pats `TankAssembler`. Pirmo boto scenarijus apima ir registro konstravimą, o kartotinio boto scenarijuje jau yra `Basic` prototipas.

| Režimas | Sukurti registrą, ns / B | Sukurti registrą ir pirmą botą, ns / B | Kartotinis botas, ns / B |
|---|---:|---:|---:|
| Direct | 460 / 2 248 | 669 / 2 720 | 154 / 472 |
| Delayed | 182 / 952 | 463 / 2 016 | 132 / 472 |
| Protected | 417 / 2 320 | 551 / 2 792 | 126 / 472 |
| Counted | 435 / 2 344 | 546 / 2 816 | 132 / 472 |

Antroje lentelėje parodytas apytikslis **išlaikomos valdomosios atminties** dydis. Sukurta 2 000 vienu metu gyvų registrų. Prieš ir po matavimo iškviesta `GC.GetTotalMemory(true)`, o skirtumas padalytas iš registrų skaičiaus. Sukurtos botų kopijos po `Spawn()` paleidžiamos, todėl lieka registras, jo prototipai ir tarpininkai.

| Režimas | Nenaudotas registras, B | Panaudotas 1 tipas, B | Panaudoti visi 3 tipai, B |
|---|---:|---:|---:|
| Direct | 1 776 | 1 776 | 1 776 |
| Delayed | 848 | 1 232 | 1 968 |
| Protected | 1 848 | 1 848 | 1 848 |
| Counted | 1 872 | 1 872 | 1 872 |

Šiame matavime atidėtas kūrimas nenaudojamam registrui sutaupė **928 B** išlaikomos atminties. Panaudojus visus tris tipus, prototipai jau buvo sukurti, o tarpininkai liko, todėl registras užėmė **192 B daugiau** už tiesioginį variantą. Kartotinis boto sukūrimas visuose režimuose išskyrė **472 B**. Keliolikos nanosekundžių skirtumai tarp kartotinių kvietimų gali kisti pakartojus bandymą. Čia matuotas registro darbas vienoje gijoje.

Matavimui pakartoti atskirame „PowerShell“ lange iš projekto šakninio katalogo paleiskite šias komandas.

```powershell
dotnet build DeepIo.Server -c Release
$env:DOTNET_TieredCompilation = '0'
$env:DOTNET_gcServer = '0'
dotnet DeepIo.Server/bin/Release/net10.0/DeepIo.Server.dll --proxy-benchmark
```

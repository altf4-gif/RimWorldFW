# Взаимодействие мода «Кенозисы» (`Faction_Kenoses`) с другими модами

Документ-«шпаргалка» по всем точкам интеграции: какие defName, API, Harmony-цели, сигнатуры рефлексии и подводные камни
были проверены по исходникам/декомпиляции модов-зависимостей (RimWorld 1.6). Цель — переиспользовать этот материал
в будущих модах с тем же набором зависимостей без повторного реверс-инжиниринга.

> Версия игры и модов зафиксирована на 18.12.2026. При обновлении зависимостей первым делом перепроверять
> разделы «Сигнатуры» и «DefName» соответствующих модов.

---

## 0. Карта собственной сборки `Kenoses.dll`

| Файл | Ответственность |
|---|---|
| `Source/KenosesMod.cs` | Константы (`KenosesConstants`), `KenosesDefOf`, `KenosesBootstrap` (`[StaticConstructorOnStartup]`: `harmony.PatchAll()` + `EnsureRoomsSupport()`) |
| `Source/KenosesRaidPlan.cs` | Выбор базового рейда (1–3 базы) и модификаторов (взвешенные подмножества), `PickStrategy`, `BuildExtraSquads` |
| `Source/KenosesRaidForces.cs` | Мультипликаторы рейда (`KenosesMultipliers`), пулы техники VVE (`KenosesVehiclePools`), мега-солдат (`KN_MegaSoldier`/Harmony-регенерация) |
| `Source/KenosesRaidPatches.cs` | Harmony: `IncidentWorker_RaidEnemy.ResolveRaidStrategy` (prefix), `IncidentWorker_Raid.TryResolveRaidArriveMode` (prefix, ночные рейды и барраж), `IncidentWorker_Raid.TryGenerateRaidInfo` (postfix, доп. отряды/техника/удар); `KenosesRaidExecutor.StartBarragePhase` (последовательность «обстрел → наступление») |
| `Source/KenosesWorldComp.cs` | `WorldComponent`: экспансия по таймерам (ленивая инициализация на первом игровом тике — `expansionTimersArmed`), отложенные рейды (ночь / ожидание конца барража, `mode`/`triggerTick`), очередь отложенных руин (`pendingRuins`), артобстрел, кулдаун #15 (24 ч на тайл), `HasMissileSilo` |
| `Source/KenosesWorldUtility.cs` | Создание столиц/городов/провинций/аванпостов (случайный тип из 32), `PopulateInitialWorld`, руины (с отложенной очередью), `EnsureHostileToPlayer`, вход в аванпост (`EnterOutpost`/`TryEnterOutpostNow`), Rooms-хелперы |
| `Source/KenosesWorldGenStep.cs` | `WorldGenStep` (order 550): генерация мира Surface (1 столица + 3–5 городов); на слое Rooms только очищает ванильные поселения (экспансия в Rooms стартует через 4–6 ч после начала игры) |
| `Source/KenosesMapPatches.cs` | Harmony: финализатор `Settlement.get_MapGeneratorDef` (маршрутизация CBF/VBE/Rooms), postfix `MapParent.PostMapGenerate` → `KenosesBaseFiller.Fill` + `ScatterRuinDecor` |
| `Source/KenosesWorldObjects.cs` | `WorldObjectCompProperties_Tier` / `WorldObjectComp_Tier`, `WorldObject_KenosesOutpost : MapParent` (+ `CaravanArrivalAction_StormKenosesOutpost` для штурма с генерацией карты) |
| `Source/KenosesPatchOps.cs` | Кастомная XML-операция `Kenoses.PatchOperationClonePlan` (клонирование CBF-планов) |
| `Source/KenosesReflection.cs` | Вся рефлексия по сторонним DLL: IRBM, Vehicle Framework, VRF, Ancient urban ruins, CBF-планы |

Ограничения сборки: `net472`, `AssemblyName=Kenoses`, ссылки только `Assembly-CSharp`, `UnityEngine.CoreModule`, `0Harmony`
(никаких прямых ссылок на DLL сторонних модов — только рефлексия/XML).

Сборка и установка:

```powershell
cd Faction_Kenoses\Source
dotnet build -v q -nologo
robocopy "Faction_Kenoses" "C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods\Faction_Kenoses" /MIR /XD Source
# exit code 1 = успешное копирование
```

---

## 1. Базовые API RimWorld 1.6 (слои планет, мировые объекты, рейды)

### 1.1. Слои планеты (Odyssey-эпоха, используется и Rooms)
- `PlanetTile`: конструктор `new PlanetTile(int tileId, PlanetLayer layer)`; свойства `tile.Layer` (`PlanetLayer`), `tile.LayerDef`, `tile.Valid`.
- `PlanetLayer`: `.Def` (`PlanetLayerDef`), `.IsRootSurface`, `.TilesCount`.
- `Find.WorldGrid.Surface`, `Find.WorldGrid.FirstLayerOfDef(PlanetLayerDef)` (возвращает `PlanetLayer` или `null`).
- `PlanetLayerDef`: публичное свойство `GenStepsInOrder` (`cachedGenSteps ??= worldGenSteps.OrderBy(x => x.order).ToList()`);
  приватные поля `worldGenSteps` (`List<WorldGenStepDef>`) и `cachedGenSteps` — доступ через `AccessTools.Field`.
- `WorldGenStep`: абстрактный `GenerateFresh(string seed, PlanetLayer layer)`.
- `WorldGenerator.GenerateWorld`: после game-setup шагов идёт цикл по `Find.WorldGrid.PlanetLayers.OrderBy(kvp => kvp.Key)` →
  `GeneratePlanetLayer(layer, seedString, seed)` → выполняет `layer.Def.GenStepsInOrder[i].worldGenStep.GenerateFresh(seedString, layer)`.
- `FactionGenerator.CanExistOnLayer(PlanetLayer layer, FactionDef f)`:
  - `layerBlacklist.Contains(layer.Def)` → false;
  - если `layerWhitelist` не пуст **или** слой не корневой (`!layer.IsRootSurface`) → `layerWhitelist.Contains(layer.Def)`.
  - **Важно:** пустой `layerWhitelist` = «все слои», поэтому в XML фракции всегда явно перечисляем `Surface`, а опциональные слои дописываем в рантайме.
- `FactionDef`: `layerWhitelist`, `arrivalLayerWhitelist`, `raidArrivalLayerWhitelist` (используются в `FactionGenerator`, `IncidentWorker_PawnsArrive.FactionCanBeGroupSource`, `IncidentWorker_RaidEnemy.FactionCanBeGroupSource`).
- `FactionDef.requiredCountAtGameStart=0` + `maxConfigurableAtWorldCreation=1` — фракция не создаётся автоматически, игрок выбирает её при генерации мира.

### 1.2. Мировые объекты и поселения
- `WorldObjectMaker.MakeWorldObject(WorldObjectDef)` — создаёт объект, вызывает `PostMake` (создаются comps из `def.comps`).
- `WorldObject.SetFaction(Faction)`, `WorldObject.Tile`, `WorldObject.Faction`, `WorldObject.AllComps`, `GetComponent<T>()`.
- `SettlementNameGenerator.GenerateSettlementName(WorldObject worldObject, RulePackDef rulePack = null)`.
- `Find.WorldObjects.AllWorldObjects`, `AllSettlementsOnLayer(PlanetLayer)`, `AnyWorldObjectAt(PlanetTile)`, `Add`, `Remove`, `SettlementBaseAt`.
- `TileFinder`:
  - `IsValidTileForNewSettlement(PlanetTile tile, StringBuilder reason = null, bool forGravship = false)` — проверяет `PrimaryBiome.canBuildBase`, `implemented`, `Hilliness != Impassable`, отсутствие поселения;
  - `TryFindPassableTileWithTraversalDistance(PlanetTile root, int minDist, int maxDist, out PlanetTile result, Predicate<PlanetTile> validator)`;
  - `RandomSettlementTileFor(PlanetLayer layer, Faction faction)`.
- `WorldText`/`MaterialPool.MatFrom(path, ShaderDatabase.WorldOverlayTransparentLit, color, renderQueue)` — иконка/материал на карте мира.
- Comp мирового объекта: `WorldObjectCompProperties` (поле `compClass`), `WorldObjectComp` (`Initialize(WorldObjectCompProperties)`, `PostExposeData()`, `CompInspectStringExtra()`).
- `WorldComponent(World)`: `ExposeData()`, `FinalizeInit(bool fromLoad)`, `WorldComponentTick()`; тики — `GenTicks.TicksAbs` (2500 тиков = 1 игровой час).
  **Важно:** в `FinalizeInit` (в т.ч. в конце генерации мира) `GenTicks.TicksAbs == 0`, а в игре — `Find.TickManager.TicksAbs`
  (сотни тысяч–миллионы). Поэтому таймеры экспансии нельзя инициализировать от `TicksAbs` в `FinalizeInit` — только лениво
  на первом `WorldComponentTick` в `ProgramState.Playing` (флаг `expansionTimersArmed`, сохраняется в сейв).
- `Faction.SetRelationDirect` **не работает** для пары goodwill-фракций: пишет `Log.Error("Tried to use SetRelationDirect for factions which use goodwill...")`
  и выходит. Для насильной вражды с игроком (в т.ч. при `permanentEnemy`) менять `FactionRelation` напрямую:
  `faction.RelationWith(player, true).baseGoodwill = -100` / `.kind = Hostile` (симметрично у игрока) + `Notify_RelationKindChanged`.
- `MapParent.PostMapGenerate()` — виртуальный; `Settlement.PostMapGenerate()` и `Site.PostMapGenerate()` переопределяют и вызывают `base.PostMapGenerate()`,
  поэтому Harmony-postfix на `MapParent.PostMapGenerate` срабатывает и для поселений, и для сайтов.
- `Settlement.get_MapGeneratorDef` — переопределённое свойство (`MapParent.MapGeneratorDef => def.mapGenerator ?? MapGeneratorDefOf.Encounter`).
- `WorldObjectClaim`/`WorldObjectComp_*` — см. конкретные моды.

### 1.3. Поток вражеского рейда (ваниль, проверено по декомпиляции)
`IncidentDefOf.RaidEnemy.Worker` = `IncidentWorker_RaidEnemy : IncidentWorker_Raid : IncidentWorker_PawnsArrive : IncidentWorker`.

`IncidentWorker_Raid.TryGenerateRaidInfo(IncidentParms parms, out List<Pawn> pawns, bool debugTest = false)` (не виртуальный!):
1. `ResolveRaidPoints(parms)`
2. `TryResolveRaidFaction(parms)`
3. `ResolveRaidStrategy(parms, groupKind)` — `public override void` в `IncidentWorker_RaidEnemy` (в ванили выбирает стратегию, если `parms.raidStrategy == null`)
4. `if (parms.raidArrivalMode == null && !TryResolveRaidArriveMode(parms)) return false;`
   - `TryResolveRaidArriveMode` — `public virtual bool` в `IncidentWorker_Raid`; при `false` выход **без лога**;
   - `ResolveRaidArriveMode` (пишет `Log.Error("Could not resolve arrival mode...")` и ставит `EdgeWalkIn`) ваниль напрямую не вызывает.
5. `ResolveRaidAgeRestriction(parms)`
6. `parms.raidStrategy.Worker.TryGenerateThreats(parms)`
7. `parms.raidArrivalMode.Worker.TryResolveRaidSpawnCenter(parms)`
8. `AdjustedRaidPoints(...)` → `parms.points = ...`
9. `pawns = parms.raidStrategy.Worker.SpawnThreats(parms)` (или `PawnGroupMakerUtility.GeneratePawns(...)` + `Arrive(pawns, parms)`)
10. `parms.pawnCount = pawns.Count`, `PostProcessSpawnedPawns`, `GenerateRaidLoot`.

Затем `IncidentWorker_Raid.TryExecuteWorker`: письмо (`SendStandardLetter`) → `parms.raidStrategy.Worker.MakeLords(parms, pawns)` → `return true`.

**Отсюда схема патчей Кенозисов:**
- Prefix на `IncidentWorker_RaidEnemy.ResolveRaidStrategy`: создать `KenosesRaidPlan` (по `ConditionalWeakTable<IncidentParms, KenosesRaidPlan>`),
  умножить `parms.points` на `pointsFactor`, выставить `parms.raidNeverFleeIndividual = true`, выбрать `parms.raidStrategy`, вернуть `false`.
  Если `parms.raidStrategy` уже задан кем-то до нас — уважать его.
- Prefix на `IncidentWorker_Raid.TryResolveRaidArriveMode`: для отложенного ночного рейда вернуть `__result=false; return false;` — рейд прерывается без спавна.
- Postfix на `IncidentWorker_Raid.TryGenerateRaidInfo(parms, ref List<Pawn> pawns, bool debugTest, ref bool __result)`:
  - `ref List<Pawn> pawns` в Harmony соответствует `out List<Pawn> pawns` оригинала;
  - добавлять доп. пешек в `pawns` (и `parms.pawnGroups[pawn] = 0`, если `parms.pawnGroups != null`) — тогда `MakeLords` включит их в основной лорд;
  - проверять `IsKenoses(parms.faction)` (отложенный рейд мог переразрешиться в другую фракцию).
- Отложенный ночной рейд (#12): сохранить `parms` + план в `WorldComponent` (Scribe_Deep; `IncidentParms : IExposable`),
  при наступлении ночи (`GenLocalDate.HourOfDay(map) >= 21 || < 5`) удалить план из CWT и снова добавить, затем `IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)`.
- Стратегии ванили: `ImmediateAttack`, `ImmediateAttackSmart`, `ImmediateAttackSappers`, `ImmediateAttackBreaching`, `ImmediateAttackBreachingSmart`, `StageThenAttack`.
- `MapParent.MapGeneratorDef` fallback: `MapGeneratorDefOf.Encounter`; для `Settlement` — `MapGeneratorDefOf.Base_Faction` / `Base_Player`.
- **Фракция рейда:** `IncidentWorker_RaidEnemy.FactionCanBeGroupSource` отсекает не-враждебные (`f.HostileTo(Faction.OfPlayer)`) и `deactivated` фракции,
  а `TryResolveRaidFaction` может подменить `parms.faction`, если кандидат не прошёл проверку (тогда нападает другая враждебная фракция).
  Поэтому у `Faction_Kenoses` выставлены `naturalEnemy=true` и `permanentEnemy=true` (`CanEverBeNonHostile => false`, старт Hostile/-100),
  а тест-меню перед запуском рейда вызывает `KenosesWorldUtility.EnsureHostileToPlayer` (правит `FactionRelation` в обход `SetRelationDirect`).

### 1.4. Опциональные зависимости и XML-патчи
- У `PatchOperation` **нет** `MayRequire`; условные патчи — `PatchOperationFindMod` (сравнивает `mod.Name`), но для опционального слоя выбран C#-подход в `[StaticConstructorOnStartup]`.
- У XML-узлов def-ов атрибут `MayRequire="package.id"` поддерживается (`LoadedModManager`, строка ~395) — используется для мемов/прецептов/ксенотипов DLC.
- `About.xml`: опциональный мод указывать только в `loadAfter`, **не** в `modDependencies` и **не** в `modOptionalDependencies` (если не нужен жёсткий контроль).

---

## 2. Custom Base Framework (CBF)

- PackageId: `EvilEyeGuy.CustomBaseFramework`, workshop `3813689040`, папка `1.6`.
- Namespace: `CustomBaseFramework`.

### 2.1. DefName и классы
| Что | Значение |
|---|---|
| MapGeneratorDef | `CBF_Base_Faction` |
| Планы | `CBF_Plan_Metropolis`, `CBF_Plan_City` (а также другие `CBF_Plan_*`) |
| Comp | `CustomBaseFramework.WorldObjectCompProperties_Plan` / `WorldObjectComp_Plan` |
| Def плана | `CustomBaseFramework.SettlementPlanDef` |
| GenStep | `GenStep_CBFSettlement` |

### 2.2. Поля `SettlementPlanDef` (важные)
- `factionTags : List<string>` — теги владения: сравниваются с `factionDef.defName` и `factionDef.categoryTag` (`GenStep_CBFSettlement.IstEigenerPlan`).
- `forAllFactions : bool` — брать ли план для всех подходящих фракций (если `factionTags` не совпал).
- `excludeFactions : List<string>` — defName-ы фракций-исключений.
- `share : float` (в `Gewicht`), `usable : bool`, `kind`, `techLevels`, `Sonderort`.
- `PlansFor(FactionDef d)` → `PlaeneOhneSchalter(d)`: исключает `excludeFactions`; добавляет план, если `IstEigenerPlan(plan, d)`
  (тег == defName или categoryTag); иначе — только `forAllFactions && techLevels.Contains(...)`.

### 2.3. Выбор плана при генерации карты (`GenStep_CBFSettlement.ChoosePlan(Map)`)
Порядок: `Verlieskontext.Plan` → `forcePlan` → `Siteplan(map)` → `CBFStart.Geplant(map)` → `WorldObjectComp_Plan`:
`component.EnsureAssigned(Kandidaten(map)); if (component.plan != null && component.plan.usable) return component.plan;` → взвешенный рэндом по `Kandidaten(map)`.
- `Kandidaten(map)` = `Ortskontext.PlaeneFuerSite(map, PlansFor(Ortskontext.Bauherr(map)))`.
- `EnsureAssigned(candidates)`: перекатывает план только если `plan == null || Weltherrschaft.NeuZiehen(...) || Techwirkung.NeuZiehen(...)`.
- `Weltherrschaft.NeuZiehen`: `false`, если `comp == null || plan == null || comp.vonHand || candidates == null`; иначе при `HasMap`/условиях может вернуть `!candidates.Contains(comp.plan)`.
  Так как `PlansFor(Kenoses)` содержит оба наших клона, заранее назначенный план не перекатывается.
- `WorldObjectComp_Plan` — публичные поля `plan`, `vonHand`, `bauherr`, `ruin`, ...; `PostExposeData` сохраняет `plan` (`DefStill`) и `vonHand`, `bauherr` — ссылкой.
- `AssignCbfPlan(WorldObject, planDefName)` (наша рефлексия): находит comp по `IsInstanceOfType`, ставит `plan` (и `bauherr = worldObject.Faction`).

### 2.4. Патч карты и конфликт с нашим роутером
- CBF патчит `Settlement.get_MapGeneratorDef` **postfix-ом** (`Patch_Fraktionsgenerator`, `[HarmonyPriority(0)]`):
  пропускает, если `def.mapGenerator != null`, слой `isSpace`, фракция null/игрок, выключена в настройках CBF, `IstCBFGenerator(__result)` или `Fremdmods.FremderGenerator(__result, settlement)`;
  иначе при `Fraktionsuebernahme.Uebernommen(faction)` (есть хотя бы один не-Sonderort план в `PlansFor`) или `component.vonHand` ставит `CBF_Base_Faction`.
- Наш роутер — **финализатор** на том же геттере: финализатор выполняется после всех prefix/postfix и перезаписывает `ref __result`.
  - Столица/город (`defName` `KenosesCapital`/`KenosesCity`) → `CBF_Base_Faction`;
  - провинция (`KenosesProvince`) → `KCSG_Base_Faction`;
  - тайл слоя Rooms → генератор Rooms по биому (`YellowRooms*`), иначе `CBF_Base_Faction`.
- **Следствие:** `WorldObjectDef` столицы/города/провинции НЕ должны иметь свой `<mapGenerator>` (иначе CBF-постфикс и логика CBF-выбора плана не сработают; у них его нет — только у типов аванпостов `KenosesOutpost_*` стоит `Base_Faction`).
- **Иконки на карте мира:** у столицы/города/провинции — существующие текстуры CBF (`World/WorldObjects/CBF/CBF_Metropolis`, `CBF_City`, `CBF_Village`), у типов аванпостов — существующие текстуры VOE (`WorldObjects/OutpostMining`, `OutpostDrilling`, `OutpostLogging`, `OutpostFarming`, `OutpostDefensive`, `OutpostArtillery`; лежат в `Textures/WorldObjects/Outpost*.png`). Собственных PNG у мода нет; `Material` тонирует текстуру цветом фракции (`WorldOverlayTransparentLit`, renderQueue 3550).
- Клоны CBF-планов (`Kenoses_Plan_Capital`/`Kenoses_Plan_City`) получают `worldTexture` исходного плана через `PatchOperationClonePlan`.

### 2.5. Клонирование планов XML-операцией
`Kenoses.PatchOperationClonePlan` (`Patches/KenosesPatches.xml`):
```xml
<Operation Class="Kenoses.PatchOperationClonePlan">
  <xpath>/Defs/CustomBaseFramework.SettlementPlanDef[defName="CBF_Plan_Metropolis"]</xpath>
  <newDefName>Kenoses_Plan_Capital</newDefName>
  <newLabel>kenoses capital plan</newLabel>
  <factionTag>Faction_Kenoses</factionTag>
</Operation>
```
Что делает: `CloneNode(true)` → `defName`, `label`; `forAllFactions=false`; удаляет `excludeFactions`, старые `factionTags`;
вставляет `<factionTags><li>Faction_Kenoses</li></factionTags>` перед `forAllFactions`; `share=0`; `InsertAfter(clone, source)`.
Требует `loadAfter` CBF (исходный def уже должен существовать в XML на момент патча).

Назначение плана: `FindDefByName(typeof(CustomBaseFramework.SettlementPlanDef), planDefName)` через `DefDatabase<SettlementPlanDef>.GetNamedSilentFail`.

---

## 3. Vanilla Base Generation Expanded (VBE) + KCSG

- PackageId: `VanillaExpanded.BaseGeneration` (workshop `3209927822`), фреймворк KCSG (workshop `2023507013`).
- MapGeneratorDef: `KCSG_Base_Faction`.
- Интеграция через `FactionDef/modExtensions` (НЕ через XML-патч на чужой def):
```xml
<modExtensions Inherit="false">
  <li Class="KCSG.CustomGenOption">
    <chooseFromSettlements>
      <li>VBGE_OutlanderProduction</li>
      <li>VBGE_OutlanderMining</li>
      <li>VBGE_OutlanderLogging</li>
      <li>VBGE_OutlanderDefence</li>
      <li>VBGE_OutlanderFields</li>
    </chooseFromSettlements>
    <preventBridgeable>true</preventBridgeable>
  </li>
</modExtensions>
```
- `Inherit="false"` обязателен, чтобы не унаследовать `KCSG.CustomGenOption` родителя (`OutlanderFactionBase`).
- CBF считает `KCSG_Base_Faction` «чужим генератором» (`Fremdmods.FremderGenerator`) и не трогает его; наш финализатор всё равно выставляет провинциям `KCSG_Base_Faction`.
- Планы `VBGE_*` выбираются KCSG по фракционному `CustomGenOption.chooseFromSettlements` + `preventBridgeable`.

---

## 4. Vanilla Outposts Expanded + Additional Outposts + Factory Add-On

- PackageId: `vanillaexpanded.outposts`, `MrHydralisk.VOEAdditionalOutposts`, `Scorpio.VOEFactory`.
- В Кенозисах аванпост — **собственный** `WorldObject_KenosesOutpost : MapParent`, а не класс VOE (классы `Outposts.Outpost`/`VOE.Outpost_*` игроцкие — требуют пешек-работников). Типов 32: VOE базовый (13: Mining, Drilling, Logging, Farming, Defensive, Artillery, Encampment, Hunting, Production, Scavenging, Science, Town, Trading), VOE Additional Outposts `2873841790` (12: ConstructionSite, FieldHospital, Restaurant, Circus, Embassy, BorderPost, MercenaryCamp, Prison, Ranch, EducationalCenter [Biotech], Church [Ideology], Fishing [Odyssey]; `Outpost_Bank` не берётся — патч только для 1.4), VOE Factory Add-On `3658808349` (7: Vault, ChemLab, Ironworks, MilitaryComplex, TextileMill, ProstheticLab, Recycling). Все с `<worldObjectClass>Kenoses.WorldObject_KenosesOutpost</worldObjectClass>`, `<mapGenerator>Base_Faction</mapGenerator>`, `texture`/`expandingIconTexture` = существующие VOE-текстуры (`WorldObjects/Outpost*`, `SO_Drug/SO_Forge/SO_Military/SO_Prosthetic/SO_Textile/SO_Vault/OS_Recycling`), поле `parentCityId`, имя через `SettlementNameGenerator.GenerateSettlementName(outpost)`, `SetFaction(faction)`, `Find.WorldObjects.Add`; `CreateOutpost` выбирает тип случайно (`GetNamedSilentFail`, безопасно при отсутствии аддона).
- Внешний вид: `Material` (из `def.texture` с тонировкой цветом фракции), `ExpandingIcon` (из `FactionIcon`), `Label` (своё имя или `base.Label`), `GetInspectString` (`KN_OutpostInspect` с подписью типа из `def.label`).
- Вход/штурм: `MapParent.GetFloatMenuOptions` → `CaravanArrivalAction_Enter` требует `HasMap`, а у аванпоста карты нет. Поэтому `WorldObject_KenosesOutpost.GetFloatMenuOptions` добавляет свой `CaravanArrivalAction_StormKenosesOutpost` («Штурмовать <имя>») до появления карты; `CaravanArrivalActionUtility.GetFloatMenuOptions` даёт и Dev-режим «instantly». `KenosesWorldUtility.EnterOutpost` генерирует карту через `GetOrGenerateMapUtility.GetOrGenerateMap(tile, null)` (берёт `MapGeneratorDef` аванпоста — `Base_Faction`), шлёт письмо `LetterCaravanEnteredEnemyBase`, вызывает `Notify_GeneratedPotentiallyHostileMap`, ставит караван на тайл и входит `CaravanEnterMapUtility.Enter(..., CaravanEnterMode.Edge, DoNotDrop, draftColonists: true)`. После генерации работает и штатный `MapParent` Enter. Тест-меню использует `TryEnterOutpostNow`.
- Моды VOE остаются жёсткими зависимостями (контент/производство), но их C#-классы аванпостов не используются; при желании легко перевести на `WorldObjectComp`-подход VOE.

---

## 5. InterRim Ballistic Missile (IRBM)

- PackageId: `kazepsi.irbm`, workshop `3682304832`, DLL `1.6/Assemblies/IRBM.dll`, namespace `IRBM`.
- ThingDefs (здания, `BuildingArtificial`): `IRBM_MissileSilo`, `IRBM_MissileSilo_Medium` — ставятся в столицах/городах (`KenosesBaseFiller.Fill`), при успехе → `KenosesWorldComp.NotifySiloEstablished()`.
- Defs ракет: `MissileWarheadDef` (категории `Tactical`, `AntiAir`, `Strategic`; поля `techLevel`, `aiCanUse=true` по умолчанию, `factionsCanUse`, `drill`), `MissileBodyDef` (поля `techLevel`, `aiCanUse=true`, `landLaunched=true`, `submarineLaunched=false`, `minRange`, `maxRange`, `compatibleWarheads`, `factionsCanUse`).
- Тактические боеголовки AI: `IRBM_Warhead_Tactical_HE/Cluster/Inferno` — `techLevel = Spacer` (5). Обычные наземные носители: `IRBM_LGM_25C`, `IRBM_DF_5`, `IRBM_PGM_11`, `IRBM_BGM_109`, `IRBM_YJ_8`, `IRBM_SM_2`, `IRBM_SM_6`, `IRBM_HQ_9` (Spacer).
- **Подводный камень:** `faction.def.techLevel` у Кенозисов `Industrial` (4) < `Spacer` (5), поэтому в `SelectWarheadByTechLevel`/`SelectBodyByTechLevel`
  передаём `TechLevel.Spacer`, а не `faction.def.techLevel` (иначе всегда `null`).

### 5.1. `IRBM.AIFactionMissileUtility` — проверенные сигнатуры
| Метод | Сигнатура |
|---|---|
| `HasAnyLaunchCapability` | `static bool (Faction)` — true, если у фракции есть базы или доступен submarine-носитель + океан |
| `SelectWarheadByTechLevel` | `static MissileWarheadDef (Faction, TechLevel, string category, bool mustHaveDrill = false)` — фильтр `w.techLevel <= techLevel && w.aiCanUse && (factionsCanUse пуст или содержит defName)` |
| `SelectBodyByTechLevel` | `static MissileBodyDef (Faction, TechLevel, MissileWarheadDef)` — фильтр по `techLevel`, `aiCanUse`, `factionsCanUse`, `compatibleWarheads` |
| `TrySelectLaunchSource` | `static bool (Faction, PlanetTile target, MissileBodyDef, out PlanetTile launchTile, out WorldObject launchSite, out string sourceName, bool ignoreRange = false)` — ищет базу фракции с `Tile.tileId != target.tileId` (при `ignoreRange` без проверки дальности) |
| `SelectImpactCell` | `static IntVec3 (Map, bool canDrill = true, bool allowPlayerTarget = true)` — при `canDrill=false` целится в колонистов/постройки без толстой крыши |
| `LaunchMissile` | `static void (Faction, MissileBodyDef, MissileWarheadDef, PlanetTile launchTile, PlanetTile targetTile, IntVec3 targetCell = default, Vector3 targetVec = default, Pawn targetPawn = null, WorldObject_Satellite targetSatellite = null, WorldObject_Missile targetMissile = null, MapParent targetMapParent = null)` — 11 параметров |

### 5.2. Вызов через рефлексию
`KenosesReflection.InvokeStatic(Type, name, object[] args)` ищет `public static` метод по имени и числу параметров;
`out`-параметры передаются слотами `object[]` (после `Invoke` читаем `selectArgs[3]` как `PlanetTile`).
Порядок вызова в `TryLaunchIrbmStrike(Faction, Map)`:
`HasAnyLaunchCapability` → `SelectWarheadByTechLevel(..., "Tactical", false)` → `SelectBodyByTechLevel` → `TrySelectLaunchSource(..., ignoreRange: true)` → `SelectImpactCell(map, false, true)` → `LaunchMissile(..., map.Parent)`.
При любой неудаче — `false`, и `KenosesRaidExecutor.ApplyExtras` планирует скриптовый обстрел (`ScheduleBarrage`: `GenExplosion.DoExplosion` раз в 35–95 тиков).
Кулдаун #15: `strikeReadyTick[ключ тайла] = TicksAbs + 24*2500` (`StrikeKey(map) = tile.tileId * 397 ^ 17`).
Условие доступности #15 (`ModifierEligible`): `HasMissileSilo(faction) && CanStrike(map)`;
`HasMissileSilo` = флаг `siloEstablished` (сохраняется) **или** на загруженной карте фракции есть здание с defName `IRBM_MissileSilo*`
**или** у фракции есть поселение тира Capital/City (в каждом по построению есть шахты).

---

## 6. Vehicle Framework + Vanilla Vehicles Expanded (VVE)

- Фреймворк: `SmashPhil.VehicleFramework` (DLL `Vehicles.dll`, `SmashTools.dll` в workshop `3014915404`), контент VVE — `3014906877`, VVE Upgrades — `3302208420`, VVE Tier 3 — `3047892432`.
- `Vehicles.VehicleDef : ThingDef` → искать через `DefDatabase<ThingDef>.GetNamedSilentFail(name)` (в `DefDatabase<ThingDef>` попадают все `OfType<ThingDef>()`, включая подклассы);
  проверка `def.GetType().FullName == "Vehicles.VehicleDef"`.
- `Vehicles.VehicleSpawner.SpawnVehicleRandomized(VehicleDef vehicleDef, IntVec3 cell, Map map, Faction faction, Nullable<Rot4> rot = null, bool autoFill = false)` → `VehiclePawn` (`: Pawn`).
  Вызов через рефлексию: `args[0]=def; args[1]=cell; args[2]=map; args[3]=faction;` далее `bool`-параметр → `autoFill`, остальные → `null`.
- Используемые defName (все 36 машин VVE + Upgrades + Tier 3, пулы `KenosesVehiclePools`): танки Roadkill/Bulldog/Badger/Paladin/Marshal/Highwayman (+ Bunsen при #5), мототехника Snatcher/Tango/Roadrunner/Charley/Wisent/Highwayman/Prowler/Dirtbike/BangBus, вертолёты Mosquito/Louie/Cherokee, лодки Trawler/Dinghy, артиллерия Udar/Burya/Scytheman/Toad, тяп-ляп Hermano/Springbok/BangBus/Dirtbike/Prowler/Traveller/Mule/Wagon/BigRig/Nomad/Lightning, десант Warbird/Smuggler/Frog/Toad, РСЗО Scytheman/Burya/Udar/Goliath/Toad; парковка в городах — `KenosesReflection.BaseVehicleDefs` (VVE_Bulldog/Prowler/Wisent/BangBus/Traveller/Roadkill).
- Где используются: `KenosesBaseFiller.Fill` — парковка техники в столице/городе; `KenosesRaidExecutor.ApplyExtras` — базы 16–19 и модификаторы #13/#14/#24/#25/#26 (выбор по весам тиров: Tier1 ×1.4, Tier2 ×1.15, Tier3 ×1.0 ±20%; для лодок предпочтителен водный тайл).

---

## 7. Vehicle Raid Framework (VRF)

- PackageId: `gabrieel1482.raidvehicleframework`, workshop `3667863988`, DLL `1.6/Assemblies/VehicleRaidFramework.dll`, namespace `VehicleRaidFramework`.
- `LordJob_VehicleRaid : LordJob` (есть пустой конструктор для загрузки и боевой):
  `LordJob_VehicleRaid(Faction faction, int stayTicks = 0, VRF_NaturalRaidBehavior behavior = VRF_NaturalRaidBehavior.ImmediateAssault, int holdTicks = 0)`
  (если `stayTicks <= 0` → случайно 30000..45000).
- Enum `VehicleRaidFramework.VRF_NaturalRaidBehavior` → `ImmediateAssault`.
- Наш `TryCreateVrfLord(faction, map, vehicles, stayTicks)`: ищет ctor `(Faction, int)` → если нет, `(Faction, int, VRF_NaturalRaidBehavior, int)` + `Enum.Parse(..., "ImmediateAssault")`;
  затем `LordMaker.MakeNewLord(faction, job, map, vehicles)`.
- Если лорд не создан — машины добавляются в основной `pawns` рейда (`parms.pawnGroups[vehicle] = 0`), их ведёт ванильный `LordJob_AssaultColony`.
- #14 требует очков ≥ 800 (`ArmoredRaidMinPoints`); #13 и #14 взаимоисключаемы (остаётся #14 с `reinforcedArmor=true`).

---

## 8. Фортификации и турели

- Моды: Fortification Industrial (`Aoba.Fortress.Industrial`), Citadel, Nuclear Dawn, Frontier, `AOBA.Framework`, `VanillaExpanded.VFESecurity`, Fortified Features.
- DefName турелей (ThingDef, все проверены в workshop `2561619583` [FT_*] и `2887532326` [FTC_*]):
  `FT_TurretAA`, `FT_TurretQuadAA`, `FTC_TurretTwinHeavyFlak`, `FTC_Autocannon_Turret`, `FTC_Bunker_Turret`, `FTC_TwinMG_Turret`, `FTC_Katyusha_Turret`.
- Спавн: `ThingMaker.MakeThing(def, null)` → `thing.SetFaction(faction)` → `GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near, out placed)` → fallback `GenSpawn.Spawn(thing, cell, map, Rot4.Random)`.
- Наборы по тирам: столица — `CapitalTurrets` (10 шт.), город — `CityTurrets` (6), провинция — `ProvinceTurrets` (2), аванпост — `OutpostTurrets` (1); радиус 26 от центра карты.
- Плюс ракетные шахты: `IRBM_MissileSilo_Medium` (город/столица, радиус 24), `IRBM_MissileSilo` (столица, радиус 28).

---

## 9. Ancient Urban Ruins

- PackageId: `XMB.AncientUrbanrUins.MO`, workshop `3316062206`; namespace `AncientMarket_Libraray`.
- WorldObjectDef: `AM_CustomSite`; класс `AncientMarket_Libraray.CustomSite : Site` (публичное поле `mapDef` — prefab-карта).
- SitePartDef: `AM_StreetSite` (вес 3), `AM_ReserveSite` (вес 2), `AM_MALL_S_Site`, `AM_MALL_L_Site`.
- ModExtension: `AncientMarket_Libraray.ModExtension_Map`, публичное поле `maps` (`IList` def-ов карт) — лежит в `partDef.modExtensions`.
- Алгоритм `KenosesReflection.TryCreateAncientRuinSite(PlanetTile)`:
  1. `WorldObjectMaker.MakeWorldObject(AM_CustomSite)` → `as Site`;
  2. случайный `SitePartDef` из списка (с повторами-весами);
  3. из `ModExtension_Map.maps` случайный `mapDef` → `mapDefField.SetValue(site, mapDef)`;
  4. `site.Tile = tile`;
  5. `parms = partDef.Worker.GenerateDefaultParams(points, tile, null)` (points из `StorytellerUtility.DefaultSiteThreatPointsNow()`, иначе 350);
  6. `site.AddPart(new SitePart(site, partDef, parms))`; `site.desiredThreatPoints = points`;
  7. `site.customLabel = "Kenoses_RuinSiteName".Translate(partDef.label)`; `Find.WorldObjects.Add(site)`.
- Размер карты: мод патчит `Site.get_MapSize` (HarmonyPostfix) — берёт `mapDef.size`; `mapGenerator` у `AM_CustomSite` пуст → `Encounter`;
  префаб спавнит `SitePartWorker_CustomMap.PostMapGenerate` (требует `map.Parent is CustomSite { mapDef != null }`, иначе `Log.Error("Null map def:...")`).
- Декор (`ScatterRuinDecor` в `KenosesBaseFiller.Fill`): кластеры ThingDef `AM_Ancient*` (RustedCar/Jeep/Truck/Fence/Hydrant/ATM/VendingMachine/... )
  и `AM_Filth_*` (ScatteredDocuments/MoldyUniform/OilSmear/DriedBlood) в кольце 38..(minSize/2−14) от центра, карты ≥ 90 тайлов, вне радиуса 22 от центра; `GenSpawn.Spawn`.
- Спавн сайтов руин: `TrySpawnRuinsAround` в `CreateSettlement` для города (шанс 0.8, 35% второй, 2..6 тайлов) и провинции (шанс 0.5, 1 сайт, 2..5 тайлов; fallback радиус +6); валидатор `IsValidRuinTile` (не занят, биом `implemented && canBuildBase`, не Impassable).

---

## 10. Rooms (Yellow Rooms) — ОПЦИОНАЛЬНАЯ зависимость

- PackageId: `arsiy.rooms`, workshop `3783136605`; в `About.xml` — **только `loadAfter`**, без `modDependencies`.
- Слой: `PlanetLayerDef` defName `YellowRooms` (файл `Defs/Misc/YellowRooms_PlanetLayer.xml`); инжектится в сценарии через `ScenPart_PlanetLayer` + Harmony-патчи мода
  (`Scenario.ExposeData`, `WorldGrid.CreateRequiredLayers`).
- Биомы/генераторы карт (имена совпадают): `YellowRooms`, `YellowRooms_PoolRooms`, `YellowRooms_Parking` (`MapGeneratorDef`s в `Defs/MapGeneration`).
- GenSteps слоя: `YellowRooms_Terrain` (order 0, `WorldGenStep_YellowRoomsTerrain`), `YellowRooms_Factions` (order 100, `WorldGenStep_YellowRoomsFactions`) — оба раньше нашего 550.
- Мод сам патчит `MapParent.get_MapGeneratorDef` (`Patch_CampMapGenerator`: биом `YellowRooms*` → генератор с тем же именем) и `Site.get_MapSize` (`Patch_CampMapSize`).
- Включение в рантайме — `KenosesBootstrap.EnsureRoomsSupport()`:
  1. `DefDatabase<PlanetLayerDef>.GetNamedSilentFail("YellowRooms")`; если `null` → тихий выход (без логов/ошибок);
  2. в `FactionDef`: в `layerWhitelist`, `arrivalLayerWhitelist`, `raidArrivalLayerWhitelist` добавить `roomsLayer` (если ещё нет);
  3. `WorldGenStepDef stepDef = DefDatabase<WorldGenStepDef>.GetNamedSilentFail("Kenoses_ExpansionSeed")`;
     если `!roomsLayer.GenStepsInOrder.Contains(stepDef)` → `AccessTools.Field(typeof(PlanetLayerDef), "worldGenSteps")` → `List<WorldGenStepDef>.Add(stepDef)`;
     `AccessTools.Field(typeof(PlanetLayerDef), "cachedGenSteps").SetValue(roomsLayer, null)`;
  4. лог `[Kenoses] Optional Rooms (Yellow Rooms) integration enabled.`.
- Генерация мира: `WorldGenerator.GenerateWorld` идёт по всем `PlanetLayers` (включая YellowRooms), поэтому наш геншаг 550 выполняется и на слое Rooms:
  на генерации мира он только очищает поселения Кенозисов из Rooms (`ClearKenosesSettlements`), колония там не создаётся.
- Экспансия в Rooms отложена на 4–6 игровых часов после **реального** старта игры: таймеры (и Surface, и Rooms)
  взводятся лениво на первом `WorldComponentTick` в `ProgramState.Playing` (`ArmExpansionTimersIfNeeded`): `nextExpansionTick = now`,
  `nextCapitalTick = now + 15000`, `roomsExpansionStartTick = now + Rand(10000..15000)`. Значения сохраняются в сейв
  (`knExpansionTimersArmed`, `knRoomsExpansionStartTick` и т.д.); в старых сейвах без флага таймеры перевзводятся при первом тике.
  Раньше инициализация была в `FinalizeInit` от `GenTicks.TicksAbs == 0`, поэтому Rooms «стартовали» на первом же тике игры.
  Когда таймер истёк (`ProcessRoomsExpansion`), если в Rooms ещё нет поселений Кенозисов, вызывается
  `PopulateInitialWorld(faction, roomsLayer)` — 1 столица + 2–4 города (через `TryFindRandomValidTile`, потому что у биома
  `YellowRooms` нулевой вес выбора поселений — `RandomSettlementTileFor` ругался бы ошибками). Если слой уже заселён
  (например, кнопкой тест-меню или в старом сейве), он не пересоздаётся.
- Темп экспансии: новая столица — раз в 6 игровых часов (15000 тиков); города (до 5 на столицу) — 0.5–3 ч на постройку (`ExpansionDelayMin/MaxTicks`); провинции (до 10 на столицу) — 6–18 ч (`ProvinceDelayMin/MaxTicks`); аванпосты (до 25 на город, по одному за шаг) — первый через 3–9 ч (`OutpostFirstDelayMin/MaxTicks`), далее 2–6 ч (`OutpostDelayMin/MaxTicks`); древние руины — через 12–36 ч после родительского города/провинции (`RuinDelayMin/MaxTicks`, очередь `pendingRuins` с сохранением в сейв).
- Экспансия в Rooms: обычные циклы `KenosesWorldComp` по `capital.Tile.Layer`; новая столица может появиться в Rooms
  только после старта Rooms-экспансии (`MaxRoomsCapitals=2`, шанс 0.35 на капитал), города основываются в том же слое.
  При отсутствии мода Rooms таймер просто не срабатывает (слой не найден).
- Карты: для тайлов Rooms `Patch_KenosesSettlementMapGenerator` ставит генератор по биому (`GetRoomsMapGenerator`); `AssignCbfPlan`, руины и `KenosesBaseFiller.Fill` для Rooms-тайлов/карт пропускаются.
- `IsRoomsTile` = `tile.Valid && tile.Layer.Def.defName == "YellowRooms"`; `IsRoomsMap(map)` — биом начинается с `YellowRooms` или `Parent.Tile` на слое Rooms.
- **Подводные камни:** не ставить CBF-планы/`WorldObjectComp_Plan`-логику на Rooms-тайлы; не полагаться на `RandomSettlementTileFor` для слоя Rooms;
  `FactionGenerator.CanExistOnLayer` для не-корневого слоя требует `layerWhitelist.Contains(layer.Def)`; `PatchOperation` не умеет `MayRequire`.

---

## 11. Идеология, мемы, ксенотипы, культура (XML)

- `FactionDef.forcedMemes Inherit="False"` + `MayRequire` у каждой `<li>`: `Structure_OriginChristian` (Ideology), `VME_Gestalt`, `VME_HardcoreIndustrialism`, `AM_Monastic`.
- `requiredPreceptsOnly=true`, `disallowedPrecepts Inherit="False"` — детерминированный набор прецептов.
- `allowedCultures Inherit="False"><li>Kenotic</li>` — своя культура `Kenotic`.
- `fixedLeaderKinds` = `KN_Voice` (лидер не попадает в рейды рядовым).
- `xenotypeSet Inherit="False"` (пустой) — обычные люди.
- `pawnGroupMakers Inherit="False"` — свои группы `Combat` (4 варианта), `Peaceful`, `Trader`, `Settlement`, `Settlement_RangedOnly`.
- `raidLootMaker` = `KenosesRaidLootMaker` (`ThingSetMaker_MarketValue` с `fixedParams.filter.thingDefs`).
- `modExtensions Inherit="false"` — `KCSG.CustomGenOption`.

---

## 12. Как переиспользовать это в новом моде (экономия токенов)

1. Приложить этот файл (или его разделы) к первому сообщению — не придётся заново декомпилировать `IRBM.dll`, `Vehicles.dll`, `VehicleRaidFramework.dll`, CBF-исходники, KCSG и Rooms.
2. Готовые к переносу куски кода (копировать с заменой имён/defName):
   - `KenosesPatchOps.cs` — `PatchOperationClonePlan` (без изменений);
   - `KenosesReflection.cs` — `InvokeStatic`, `TrySpawnVehicles`, `TryCreateVrfLord`, `TryCreateAncientRuinSite`, `AssignCbfPlan`, `FindDefByName`;
   - `KenosesMapPatches.cs` — финализатор `Settlement.get_MapGeneratorDef` + `KenosesBaseFiller` (`TryPlaceBuilding`, `ScatterRuinDecor`);
   - `KenosesWorldComp.cs` — каркас `WorldComponent` (таймеры экспансии, отложенные рейды, `ScheduleBarrage`, `CanStrike/SetStrikeUsed`);
   - `KenosesMod.cs` — `KenosesBootstrap` + `EnsureRoomsSupport` (шаблон опциональной интеграции);
   - `KenosesWorldGenStep.cs` + `Patches` — шаблон регистрации геншага на Surface и в рантайме на слой Rooms.
3. Что всё равно придётся делать заново: XML-контент (фракция, пешки, оружие/одежда, локализация, идеология), уникальную C#-логику нового мода, проверку в игре.
4. Ориентировочно: основная стоимость первой реализации — исследование чужих модов и подбор точек интеграции; с этим документом и кодовыми шаблонами интеграционная часть нового мода будет заметно дешевле (в разы по числу шагов «поиск → декомпиляция → проверка сигнатур»), хотя генерация нового XML-контента останется сопоставимой.

### 6.1. Дополнительные моды машин (опционально, только по defName)
- **Utility Vehicle** (`UV.LUNARTIKA`, workshop `3627439568`): `UV_A` — Moto / TyapLyap.
- **HUMVEE** (`HMV.LUNARTIKA`, `3824413979`): `HMV_A` — Moto.
- **GTek's Vehicles**: `HID_Navistar_M2HB` (MaxxPro MRAP, `3290888503`) — Tank / Moto; `HID_98Forester` (`3367924127`) и `HID_21F150Lariat` (`3410965054`) — Moto / TyapLyap.
- **CV90** (`Samael.Vehicles`, `3017155329`): `SV_CVNinety` — Tank.
- **Titan Vehicles Continued + Titan Vehicles (Continued)** (`JAHV.SpacerVehiclesHAL.CONTINUED` / `zal.spacervehicleshal`, `3231024121` / `3837999796`): `JASV_Warchief`, `JASV_Superchief` — Tank; `JAHV_Avenger` — Helicopter; `JAHV_Conquistador` — Boat. Все Titan-машины выбираются только при градации мультипликатора «Много» и выше (`KenosesVehiclePools.IsManyOrHigher`).
- **Alpha Vehicles - Early Cars** (`3337198188`): 10 машин `AV_*` — TyapLyap.
- **Alpha Vehicles - Early Flight** (`3746459582`): 8 самолётов `AV_*` — пул Desant (для вылетов авиации); `AV_HandleyPage` — тяжёлый бомбардировщик, при градации «Много»+ сбрасывает 50 солдат за раз.
- **Snow Crawler (Continued)** (`zal.snowcrawler`, `3558174046`): `SCWintermute`. В зимних/снежных биомах (тундра, тайга, ледяные щиты, бореальный лес, температура ≤ 0) 60–70% (шанс 65%) небоевых машин в пулах Moto/TyapLyap заменяются на Snow Crawler; вне зимы не выбирается.
- Все дефы ищутся через `DefDatabase<ThingDef>.GetNamedSilentFail` — при отсутствии мода машина просто пропускается. PackageId перечислены в `About/About.xml` (`loadAfter`).

### 6.2. Рейды раунда 2: авиация, химия/ЭМИ, фортификации, огнемётчики
- **Авиация (VVE + Alpha Vehicles Early Flight):** полёт рисует `ThingDef KenosesFlyover` (`thingClass Kenoses.KenosesFlyoverThing`, наследник `Thing`; `drawerType RealtimeOnly`, `altitudeLayer MoteOverhead`) — позиция в `DrawPos`, графика `Graphic_Multi` из текстуры машины (`GraphicDatabase.Get<Graphic_Multi>`), звук — `SoundDef`-ы VVE (`VVE_VehicleRotorAirplane`, `VVE_VehicleEngineRocket`, `VVE_VehicleRotorHelicopter`, `VVE_VehicleRotorHeavyHelicopter`, `VVE_VehicleEngineHeavy`) через `SoundStarter.TrySpawnSustainer`. Десант — `DropPodUtility.DropThingsNear(center, map, things, 110, false, false, true, false, true, faction)` + `LordJob_AssaultColony`; Toad — `GenExplosion.DoExplosion(..., DamageDefOf.Bullet, ...)`. Вертолёты садятся через `KenosesReflection.TrySpawnVehicles` + `KenosesVehiclePainter.PaintAll` + `TryCreateVrfLord`, при неудаче улетают. Дефы отсутствующих модов пропускаются через `GetNamedSilentFail`.
- **Химия (#27) — Biotech + Odyssey:** `Gun_ToxbombLauncher`, `Weapon_GrenadeTox`, `Apparel_GasMask`, `Apparel_PackTox` (Biotech; патчи `Patches/KenosesWeaponTags.xml`, `Patches/KenosesDlcGear.xml` условные — без Biotech химик получает тег `ShortShots`), снаряды `Bullet_Shell_Tox` (Biotech), погода `ToxRain` (Odyssey `Defs\WeatherDefs\Weathers.xml`) и условие `NoxiousHaze` (Biotech `Defs\GameConditionDefs\GameConditions_Misc.xml`). Запуск: `map.weatherManager.TransitionTo(WeatherDef)` (держится каждый тик компонента мира) + `GameConditionMaker.MakeCondition(def, duration)` / `map.GameConditionManager.RegisterCondition(cond)`; фолбэк взрыва — `GenExplosion.DoExplosion(..., DamageDefOf.ToxGas, ..., postExplosionGasType: GasType.ToxGas)`. Отложенные залпы — `Projectile.Launch(null, origin, target, target, ProjectileHitFlags.All)` из клетки у края карты.
- **ЭМИ (#28) — Core:** `Gun_EmpLauncher`, `Weapon_GrenadeEMP`, `Shell_EMP`, `Bullet_Shell_EMP`, `DamageDefOf.EMP`; проверка роботов игрока — `map.mapPawns.PawnsInFaction(Faction.OfPlayer)` + `RaceProps.IsMechanoid`; цели ЭМИ-залпов — мехи игрока, затем `Building_Turret` игрока, иначе клетка окраины.
- **Фортификации (#20):** приоритет дефов — VFES (`VFES_Trench`, `VFES_BarbedWire`, `VFES_Turret_Minigun`), Fortifications Industrial (`FT_Sandbag`), ванильный фолбэк (`Sandbags`, `Barricade`, `Turret_MiniTurret`, `Turret_Autocannon`). Фрейм создаётся через `GenConstruct.CanPlaceBlueprintAt` + `GenConstruct.PlaceBlueprintForBuild` + `Blueprint.TryReplaceWithSolidThing` (получается `Frame`), сапёры `KN_Sapper` достраивают его джобом `JobDefOf.FinishFrame`, гарнизон — `LordToil_DefendPoint` с переопределённым `LordToilTick`.
- **Животные (#29):** `PawnKindDef` пула — `Warg`, `Boomalope`, `Thrumbo` (Core), `Toxalope` (Biotech), `Mastodon`, `Wolf_Great`, `Tiger`, `Gorilla`, `Alligator` (Odyssey); отсутствующие пропускаются. Озверение — `pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter, ..., forced: true)`.
- **Огнемётчики (#5):** Harmony-патч `JobGiver_AIFightEnemy.TryGiveJob` (prefix, `Patch_KenosesFlamethrowerArson`): для `KN_Flamethrower` при активном таймере карты в `KenosesWorldComp` ищет `Plant` (`def.plant.IsTree` — приоритет 0; `Harvestable`/`Sowable` — приоритет 1) в радиусе оружия с `GenSight.LineOfSight` и выдаёт `JobMaker.MakeJob(JobDefOf.AttackStatic, target)`; без цели возвращает `true` (обычный `TryGiveJob`).
- **Синхронизация таймеров:** `KenosesWorldComp` хранит `toxWeatherUntil` и `arsonUntil` (словари map.uniqueID → абсолютный тик, сохраняются в сейв); `pendingHazards` — runtime-only, очищается в `FinalizeInit`.

## Раунд 4: исправления интеграций

- **Авиация (VVE / Alpha Vehicles Early Flight):** дефы авиации используют `graphicClass=Vehicles.Graphic_Vehicle` и шейдер `CutoutComplexPattern` (текстуры `_north/_east/_south/_west` + маски `*_m`). Маркер `KenosesFlyover` рисует их через `KenosesAircraftGraphic` (наследник `Graphic`): материалы собираются шейдером `VehicleFramework/ShaderRGB` из `ShaderTypeDef CutoutComplexRGB` с `_MainTex`, `_MaskTex` и цветами `_ColorOne/_ColorTwo/_ColorThree` (бежевая палитра Кенозисов). Высота полёта задаётся в `DrawPos` (`baseAltitude` + покачивание `bobPhase`).
- **Покраска техники:** `KenosesVehiclePainter.ApplyColor` проверяет кэш материалов VF (`RGBMaterialPool.TargetCached` / `IsMaterialCached`); `Notify_ColorChanged` вызывается только при уже созданных материалах, иначе задаются `DrawColor/Two/Three`, `ResolveGraphics` турелей и `ResetRenderStatus`. Это устраняет `Materials for ... have not been created. Out of sequence material editing.` (Тяп-ляп #19, РСЗО #26).
- **VRF-рейды техники:** `KenosesReflection.TrySpawnVehicles` спавнит машины через `VehicleSpawner.GenerateVehicle` + `VehicleCrewUtility.FillRole` + `VRF_VehiclePreparation.FinalizeSpawn`, клетки — `VehicleTrafficManager.TryFindGroupEntryPoint` / `CalculateFormationCells` / `GetSafeSpawnCell` с проверкой `IsValidSpawnCell` и свободных клеток (fallback `FindFreeVehicleCellNear`), топливо — `CompFueledTravel.Refuel`. `KenosesVrfPatches.Install` вешает префикс на `VehicleRaidFramework.CrewManager.CheckRetreat` (машины Кенозисов не отступают) и `Patch_KenosesVehicleLordMemo` блокирует memo `RaidNaturalExit` для `LordJob_VehicleRaid` Кенозисов.
- **Плацдарм #20:** новая планировка в `KenosesFoothold.PlaceFortifications` — длинная линия проволоки дальше и ниже, зигзагообразные окопы (1–3 линии по градации), мешки с разрывами, раскиданные дома 5×5 (каркасы стен/двери через `Blueprint`→`Frame`, полы/крыша), стальные бункеры, два ряда турелей, генераторы/батареи/кондуиты; `SetForbidden` вызывается только при наличии `CompForbiddable`. `LordToil_KenosesFoothold.FindFrame` отдаёт приоритет каркасам домов (Wall/Door), затем прочим.
- **Хобо #21:** `KenosesHobo.Spawn` фильтрует `PawnKindDef` (только humanlike без мехов/инсектоидов/creepjoiner/абилок/ксенонаборов/мутантов/боссов, не `Creep*`), снимает способности (`StripAbilities`), ищет гарантированно валидную клетку (`TryFindHoboCell`) и проверяет результат `GenSpawn.Spawn`; одежда — `MakeApparel` (стафф по умолчанию для `MadeFromStuff`) и покраска через `CompColorable.DesiredColor` + `Recolor()`; `ApplyExtras` выставляет `parms.raidNeverFleeIndividual = true`, `canTimeoutOrFlee=false`, `canKidnap=false`, `canSteal=false` для рейда без отступления.
- **Пехота/прочие ошибки:** `SpawnInfantry` использует `CellFinder.TryRandomClosewalkCellNear` с проверкой `InBounds`/`Walkable` и fallback; `TryPlaceArtilleryFortifications` создаёт `Barricade` со стаффом по умолчанию. Это устраняет `IndexOutOfRangeException` у пешек с абилками и `MakeThing error: Barricade ... stuff=null`.

## Раунд 5: реальная авиация и плацдарм

- **Авиация (VVE + VRF `CompVehicleHover`):** `KenosesReflection.CreateHoverAircraft` создаёт `VehiclePawn` через `Vehicles.VehicleSpawner.GenerateVehicle(VehicleDef, Faction)`, затем рефлексией вызывает private static `VehicleRaidFramework.VRF_VehiclePreparation.AddInstanceHover(vehicle, entry)` с `VRF_NaturalRaidVehicleEntry { helicopterMode=true, isSiegeDrop=false, airVehicleType="Airplane"|"Helicopter", helicopterMoveSpeed=... }`. VRF сам добавляет `CompVehicleHover` (копирует `CompProperties_VehicleHover` из `VVE_WarbirdNPC`/`VVE_MosquitoNPC` либо создаёт дефолтные: для вертолёта — с кривой `angularVelocityPropeller`, для самолёта — `FlightType.Airplane`); `flightType` и `hoverMoveSpeed` переопределяются из entry. `FillHoverAircraftCrew` до спавна заполняет все слоты `HandlingType.Movement` пилотами и остальные слоты десантом через `VehiclePawn.TryAddPawn(pawn, handler)`; `RefuelVehicle` заливает полный бак (`CompFueledTravel`), иначе `CompVehicleHover` уронит машину через 240 тиков без топлива / 180 тиков без пилота.
- **Координатор вылетов `KenosesFlightCoordinator`:** служебный `ThingDef` `KenosesFlightCoordinator` (`KenosesFlyover.xml`, `tickerType=Normal`), спавнится в `GetOrCreate` и удаляет себя после завершения всех вылетов. Стадии: `delay` → спавн у левого края (`Rot4.East`, свободная полоса ищется `FindEntryCell`/`ScoreLane`) → `CompVehicleHover.ActivateHoverNPC()` + `SetTarget(...)` → `inbound` (для вертолёта — до точки высадки в радиусе 5 клеток, для самолёта — до `dropX`; `VVE_Toad` в режиме `combat` ведёт огонь `GenExplosion` по колонистам/целям) → `DisembarkPawn` десанта + `DropPodUtility.DropThingsNear` для излишка + лорд `LordJob_AssaultColony` → `BeginExit` (`DutyDefOf.ExitMapBest` + `TryExitMapForNPC`, который сам ставит цель к ближайшему краю и вызывает `ExitMap` по достижении `MapEdgeMargin`) → `departing` (страховой `ExitMap` через 2400 тиков) → `done`. `LaunchPlanes`/`LaunchHelicopters` используют координатор при `HoverAircraftAvailable`, иначе — прежний маркер `KenosesFlyoverThing`.
- **Плацдарм #20:** `KenosesFoothold.BuildHouseFrames` и `BuildBunker` больше не создают `Blueprint`/`Frame` (у рейдеров нет склада, каркасы не достраивались и блокировали плацдарм): стены/двери/пол/крыша/сталь спавнятся готовыми через `TrySpawnFinishedThing` (`ThingMaker.MakeThing` + `GenSpawn.Spawn`, фракция, `SetForbidden(false)`). Дверь бункера ставится вдоль направления фронта. Добавлены три варианта длины фронта (`short`/`medium`/`long`, ролл `Rand.RangeInclusive(0, 9)` со смещением вероятностей по `grade`): `lengthScale` 0.68/1.0/1.36 масштабирует `halfLen` (окопы/проволока/мешки/дома), `houseCount`, `turretCount` и шаг турелей.


## Раунд 6: исправления по скриншотам и логу

- **Хим-смог (NoxiousHaze):** Harmony-префиксы `Patch_KenosesNoxiousHazeThing`/`Patch_KenosesNoxiousHazeCell` на `NoxiousHazeUtility.IsExposedToNoxiousHaze(Thing)` и `(Thing, IntVec3, Map)` возвращают `false` при `thing == null || !thing.SpawnedOrAnyParentSpawned`, `map == null`, `!pos.IsValid || !pos.InBounds(map)`; в клеточном варианте при `cell.Roofed(map)` и `cell.GetRoom(map) == null`. Это устраняет NRE при тике пассажиров внутри `VehicleRoleHandler`.
- **Авиация и world pawns:** `KenosesFlightCoordinator.BeginExit` больше не ставит `DutyDefOf.ExitMapBest` (оставлен только сброс duty), `TickDeparting` по достижении края или таймауту 2400 тиков делает `vehicle.DeSpawn(DestroyMode.Vanish)` и очищает ссылки; `KenosesReflection.DiscardUnspawnedAircraft` не вызывает `Destroy` у неспавненной машины. Без `ExitMapBest` `CompVehicleHover.TickNpcFlightExit` не вызывает `ExitMap`, поэтому world pawn `Cherokee` и `Tried to queue null region (Vehicles)` не возникают.
- **`Vehicles.Ext_Vehicles.SpawnPawnNearVehicle`:** Harmony-префикс `Prefix_SpawnPawnNearVehicle` — если `pawn.Spawned`, выполняется оригинал; если `vehicle.Spawned && vehicle.MapHeld != null && PositionHeld.InBounds(map)` и `GenAdj.OccupiedRect(vehicle).ExpandedBy(1).InBounds(map)` — оригинал; иначе пешка спавнится на ближайшей подходящей клетке (или в центре карты) без обращения к невалидной машине.
- **Покраска техники:** `KenosesVehiclePainter.PickColor` всегда возвращает `Beige` (185,170,145); `KenosesAirCoordinator.RepaintVehicles` применяет `ApplyColor(p, Beige)` ко всем машинам в снимке без проверки `MustBeBeige`.
- **VRF-лорд:** `KenosesVrfPatches.Install` дополнительно вешает `Prefix_CrewCheckAbandonment` на `VehicleRaidFramework.CrewManager.CheckAbandonment(VehiclePawn)` и `Prefix_VehicleSearchAndDestroyDuties` на `LordToil_VehicleSearchAndDestroy.UpdateAllDuties()`. Префикс подменяет логику для лордов Кенозисов: выставляет `LordJob_VehicleRaid.updatingDuties = true` на время обновления, назначает машинам `VRF_VehicleTransport` (`IsTransportVehicle`), `VRF_VehicleArmedTransport` (`IsArmedTransportVehicle`) или `VRF_VehicleSearchAndDestroy`, пехоте — `VRF_InfantryAssault_Transport` при наличии транспорта с пассажирскими слотами (`HasPassengerOnlySlots`), иначе `VRF_InfantryAssault` (duty `Defend` не перезаписывается), удаляет только мёртвые машины и не снимает машины по 300-тиковому grace-периоду. `Patch_KenosesBlockVehicleExitMap` (prefix на `Lord.GotoToil`) не даёт лорду Кенозисов перейти в `LordToil_VehicleExitMap`.
- **Пехота:** удержание `KenosesAirCoordinator.HoldTroops` отключено — пешки не получают `JobDefOf.Wait` и сразу идут в бой; это также устраняет серию `started 10 jobs in one tick` у машин, ранее терявших лорд и получавших `JobGiver_AwaitOrders`/`IdleVehicle`/`Wait_Combat`.
- **Хим-рейд (#27):** `KenosesWorldComp.StartToxEvent` регистрирует только `GameConditionDef NoxiousHaze` на 6–12 часов; `ApplyToxWeatherNow` удалён, `ProcessToxWeather` только чистит устаревшие записи `toxWeatherUntil` из старых сейвов. `KenosesHazards.ApplyChemTrails(List<Pawn>)` в `ApplyExtras` выбирает случайные ~20% гуманоидов-бойцов (не хобо, не машины) и выдаёт им `HediffDef KN_ChemTrail` (`HediffComp_ChemTrail` раз в ~30 тиков добавляет `GasType.ToxGas` в клетку пешки и клетку позади неё через `GasUtility.AddGas(cell, map, GasType.ToxGas, amount)`). Keyed `KN_TestMenu_Raids_ModTip_27` обновлён (RU/EN).
- **Плацдарм (#20):** `KenosesFoothold.TrySpawnFrame(map, def, cell, faction, rot)` создаёт `Frame` через `ThingMaker.MakeThing(def.frameDef, MadeFromStuff ? Steel : null)`, заполняет `frame.resourceContainer` полным `TotalMaterialCost()` (стаки по `stackLimit`), спавнит, назначает фракцию и снимает запрет. Стены домов и бункеров (`BuildHouseFrames`, `BuildBunker`) спавнятся через `TrySpawnFrame` (постепенная достройка сапёрами `JobDefOf.FinishFrame`), двери — готовыми, чтобы гарнизон не оказался заперт; полы/крыши, турели, генераторы, мешки, окопы и проволока остаются готовыми. `FindFrame` классифицирует дом по `f.def.entityDefToBuild` (Wall/Door).

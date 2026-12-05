# AmandsGraphics — порт на SPT 5.0 / BepInEx 6 IL2CPP

Ветка: `port/spt-5.0`. База: `main` = 1.7.0 под SPT 4.1 (BepInEx 5, `netstandard2.1`).

Целевой клиент проверки: SPT 5.0, Tarkov **1.3.5.1.48982**, Unity 6,
`E:\EscapeFromTarkov\BepInEx\interop` (185 сборок, `Assembly-CSharp.dll` 66 МБ, `RenderStack.dll`).

## Состояние: этап 0 (диагностика) — собран и задеплоен

- `AmandsGraphics.csproj` переведён на `net10.0` и ссылки из самого инсталла
  (`interop`, `core`, `plugins/sptushonka`); старые `References/*.dll` больше не используются.
- Исходники 4.1 временно исключены из компиляции (`<Compile Remove>`), собирается только `Diag/`.
- Плагин: `com.Amanda.Graphics`, `DiagPlugin : BepInEx.Unity.IL2CPP.BasePlugin`.
- Патчи только читают, ничего не меняют. Каждый включён в `try/catch`, падение одной привязки
  не ломает остальные.

Что делает диагностика: при появлении FPS-камеры печатает в `BepInEx\LogOutput.log` список всех
компонентов объекта, наличие `RenderStackVolume` и состав его `Properties` (по типам), список
активных volume в сцене. Дополнительно считает вызовы `HBAO_Core.ApplyPreset` и логирует
`NightVision.StartSwitch`.

Маркеры для чтения лога:

| Маркер | Что означает |
|---|---|
| `[diag] patch <name>: installed` | привязка к методу удалась |
| `[diag] patch <name>: FAILED ...` | метод переименован/удалён — якорь менять |
| `[diag] --- camera dump (Prism.OnEnable): 'FPS Camera' ---` | Prism жив и висит на камере |
| `[diag] components: N` + список | фактический состав FPS-камеры |
| `[diag] RenderStackVolume: ...` / `none on this object` | есть ли volume-система на камере |
| `[diag] active RenderStackVolumes: N` | какие профили реально резолвятся |
| `[diag] HBAO_Core.ApplyPreset call #N` | legacy HBAO ещё используется |
| `[diag] local Player.Init seen` | рейд живой, дамп камер выполнен |

## Диагностика в игре (1.3.5.1.48982) — факты, а не догадки

Камеры в рейде (сцена `custom_Scripts`, Таможня):

| Объект | Компоненты | Камера RenderStack |
|---|---|---|
| `FPS Camera RS` | `Camera`, `CameraLodBiasController`, `PerfectCullingCamera`, `PerfectCullingCrossSceneSampler`, `BreathController`, `StreamingController` | **MainCamera** |
| `GameplayCameraOptic(Clone)` | `Camera`, `OpticCameraUpdaterRs`, `CameraLodBiasController`, `EFT.PostEffects.OpticCullingMask` | **OpticCamera** |
| `Weapon Camera(Clone)` | `Camera`, `RenderStackBehavior`, `CameraLightSwitcher`, `StreamingController` | свой стек (1 эффект) |

Ни на одной камере нет `PrismEffects`, `FastBlur`, `HBAO_Core`, `PostProcess*`, `VolumetricLight`,
`MBOIT_Scattering`, `NightVision`. Патчи на `PrismEffects.OnEnable`, `FastBlur.Start` и
`HBAO_Core.ApplyPreset` за две сессии не вызвались **ни разу** — эти типы в сборке есть, но мёртвые.
Старые якоря по имени объекта («FPS Camera», «BaseOpticCamera(Clone)») больше не совпадают.

Рендер идёт через `RenderStackInstance.Instance` (статический, `initialized=True`):
`_renderers` = 3 камеры, `_features` = 32 фичи, `_volumeSystem` есть, но `volumes=0 playerVolumes=0`
(volume-компонентов в сцене нет — всё держится на профилях и per-camera эффектах).

`MainCamera` (FPS), 36 эффектов: `DepthOfField`, `MotionBlur`, `FastBlur`, `RadialBlur`, `NightVision`,
`Bloom`, `UltimateBloom`, `Autoexposure`, `Tonemapping`, `Sharpen`, `Vintage`, `Vignette`, `FilmicNoise`,
`Desaturate`, `DoubleVision`, `HueFocus`, `Blend`, `FastVignette`, `Wiggle`, `ColorCorrection`,
`GradingPostFx`, `CrosshairEffect`, `DeathFade`, `BloodOnScreen`, `Grayscale`, `RainScreenDrops`,
`ScreenWater`, `VisorEffect`, `InfectionEffect`, `GrenadeFlashScreenEffect`, `EyeBurn`, `FrostbiteEffect`,
`TearsEffect`, `TextureMask`, `DigitalGlitch`, `InventoryBlur`.
**`ChromaticAberration` на MainCamera нет** (есть только на оптике).

`OpticCamera`, 9 эффектов: `NightVision`, `Fisheye`, `ChromaticAberration`, `UltimateBloom`,
`FastVignette`, `PhotographicTonemapper`, `FastBloom`, `TextureMask`, `GradingPostFx`. `DepthOfField`
на оптике отсутствует.

Фичи (32), важные для мода: `HbaoFeature`, `Scattering`, `VolumetricLighting`, `ThermalVision`,
`PbrSky`, `AmbientLight`, `Aim`, `ScopeOverlay`, `Clouds`, `Flares`, `LaserBeam`, `Distortion`.

Доступ к эффекту (без дженериков, инстанциация гарантирована):
`RenderStackInstance.GetImageEffect(CameraType, Type)` / `CameraRenderer.GetImageEffect(Type)`;
`CameraRenderer._imageEffects` (`ImageEffects`) → `_imageEffects` (список) и `_effectsByType`.
Настройка значения — `эффект.VolumeValue` (`VolumeValue<T>`) + `IsEnabled`, у параметра есть `Override`
(та же семантика «мод владеет значением», что `settings.x.Override(...)` в PPv2).



Типы существуют в metadata и их члены совпадают с 4.x, но на камерах в рейде их **нет**
(см. выше), поэтому фичи, которые на них опирались, переезжают на RenderStack, а не переносятся 1:1.
Живыми в рантайме остаются только игровые данные: `Player`, `ProceduralWeaponAnimation`,
`SightComponent`/`SightNBone`, `EffectsController` (accumulators), `LevelSettings`, `ToDController`,
`TOD_Sky`, `VolumetricLight` (на оружии), `PreloaderUI`. Список членов ниже — как справочник по API:
`PrismEffects` (`toneValues`, `secondaryToneValues`, `useLut`, `tonemapType`, `OnEnable`),
`LevelSettings` (`ZeroLevel`, `SkyColor`, `EquatorColor`, `GroundColor`, `NightVision*`),
`ToDController` (`AmbientContrast`, `ScatteringBrightnessMultiplier`, `LightColor`),
`TOD_Sky.Sun/Moon/Night` (`MeshBrightness`, `MeshContrast`, `LightIntensity`),
`MBOIT_Scattering.ZeroLevel`, `HBAO_Core` (`aoSettings`, `colorBleedingSettings`, `ApplyPreset`),
`NightVision` (`NoiseIntensity`, `ApplySettings`, `StartSwitch`, `On`),
`FastBlur` (`Start`, `Hit`), `VolumetricLight` (`ExtinctionCoef`, `ScatteringCoef`, `VolumetricMaterial`),
`EffectsController` + `DesaturateMaskAccumulator` (`AddEffect`/`DeleteEffect`) +
`CC_RadialBlurAccumulator.Toggle`, `EffectAccumulator.ActiveEffects`/`MaxEffectValue`,
`ProceduralWeaponAnimation` (`CycleScopes(int)`, `CurrentScope`, `CurrentAimingMod`, `IsAiming`),
`Player` (`Init`, `IsYourPlayer`, `Position`, `ProceduralWeaponAnimation`, `IsLooking`, `HandsController.WeaponRoot`),
`SightComponent.SelectedScopeIndex`, `SightNBone.Mod`/`ScopePrefabCache`,
`OpticComponentUpdater.Awake`, `OpticSight.OnEnable`, `PreloaderUI.ShowErrorScreen(String,String,Action)`.

Чего в клиенте больше нет:

| Удалено | Замена |
|---|---|
| `PostProcessLayer`, `PostProcessVolume`, `PostProcessBundle`, `KernelSize`, `Unity.Postprocessing.Runtime` | BSG `RenderStack.dll`: `RenderStackStructure.Volumes.*`, `VolumeValue<T>` + `VolumeParameter.Override` |
| `CameraManager.Blur` / `IsActive` (теперь `ICameraManager` с `OpticsFov`) | сигнал для UI DOF брать из RenderStack/InventoryBlur |
| `EftBattleUIScreen.Show` (тип без метода) | новый якорь для HUD «AMANDS ON» |
| `TacticalComboVisualController.light_0` | `_lights` (`Il2CppReferenceArray<Light>`) |
| `BloomAndFlares`, `ColorCorrectionCurves` (есть в `Assembly-CSharp-firstpass`) | проверить в игре, висят ли ещё на камере |

RenderStack-модель (для этапа 2): у эффекта есть `VolumeValue<T>` и `IsEnabled`, у параметра —
`Override`. То есть запись значения из мода остаётся той же по смыслу, что `settings.x.Override(...)`
в PPv2. Настройки DOF: `DepthOfFieldSettings { Enabled, FocusDistance, FocusRange, Aperture, MaxBlur,
NearBlur, ForegroundOverlap }`; MotionBlur и ChromaticAberration (`Shift`, `Aniso`) аналогично;
HBAO — `HbaoSettings` + `QualityPreset`.

## Этап 1 (следующий): каркас + перенос «зелёных» фич

1. `BaseUnityPlugin`/`Awake()` → `BasePlugin`/`Load()`; `StartCoroutine` → инжектированный MonoBehaviour.
2. `ClassInjector.RegisterTypeInIl2Cpp<T>()` + `(IntPtr)` ctor для `AmandsGraphicsClass`,
   `AmandsHitEffectClass`, `AmandsToggleText`.
3. `SPT.Reflection.Patching` → `SPTushonka.Reflection.Patching`.
4. `TomlTypeConverter` для `Vector3`/`Vector4` ДО первого `Bind` (иначе `Load()` падает целиком).
5. `KernelSize` (PPv2) → `EBlurSampleCount` RenderStack или int.
6. `light_0` → `_lights`; `CameraManager.Blur` → новый сигнал; `EftBattleUIScreen.Show` → новый якорь.
7. Вернуть файлы в компиляцию по одному, начиная с тех, где нет PPv2 (`NightVision`, туман, небо,
   Prism-tonemap, фонарики, painkiller).

## Состояние порта (этап 1 + 2 выполнены)

Работает в игре и подтверждено пользователем:

| Фича | Механизм в 1.3.5 |
|---|---|
| Motion Blur | `MotionBlur.VolumeValue` (Stage/Staged/ApplyStaged), своя настройка |
| Surround DOF | `DepthOfField` на MainCamera: включается только в оптике (zoom ≥ порога, вес прицела ≥ 0.8), фокус по рейкасту, плавная сила |
| Bloom / Sharpen / Tonemapping / Vintage | соответствующие image effects, значения из конфига |
| HBAO | фича `HbaoFeature` (не компонент) → `HbaoSettings` |
| NVG | свойства + shader keyword + своя пересборка `RebuildSetupCommandBuffer`; baseline восстанавливается |
| Painkiller / Pain | аккумуляторы `EffectsController` (Add/DeleteEffect, Toggle) |
| Fog / MysticalGlow | `LevelSettings.ZeroLevel` / `SkyColor` по таблице объектов карт |
| HUD «AMANDS ON» | собственный overlay-canvas с TMP |
| Фонарики | `TacticalComboVisualController._lights` |

Осознанно не портировано:

- **Optic DOF** — на оптической камере нет `DepthOfField`; создать его можно только через
  `new DepthOfField(ImageEffectContext, DepthOfFieldProfile)` с контекстом чужой камеры и добавлением
  в живой стек. Риск краша не оправдан ради одного эффекта.
- **UI DOF** — штатный `InventoryBlur` игра анимирует сама каждый кадр; внешняя запись перетирается,
  а собственного смысла сверх ванильного размытия инвентаря нет.
- **MBOIT_Scattering** — компонент мёртв; туман покрыт через `LevelSettings.ZeroLevel` (фича
  `Scattering` даёт тот же визуальный параметр).

## Этап 2: PPv2-фичи на RenderStack

MotionBlur, Surround DOF, UI DOF, Optic DOF, Chromatic aberration (hit) — переписать на
`RenderStackVolume`/`ImageEffects.GetImageEffect<T>`. Риск: RenderStack пересчитывает параметры
из профилей по камерам; внешняя запись может перетираться — проверять в игре.

## Сборка

```bash
dotnet build AmandsGraphics/AmandsGraphics.csproj -c Release -p:SkipDeploy=true   # игра запущена
dotnet build AmandsGraphics/AmandsGraphics.csproj -c Release                      # игра закрыта: деплой
rm E:/EscapeFromTarkov/BepInEx/cache/chainloader_typeloader.dat
```

Установка пути: `-p:SPTPath=D:\...`.

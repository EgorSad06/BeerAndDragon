# Rendering: пост-эффекты URP

[← К оглавлению](README.md)

Папка `Assets/Game/Scripts/Rendering/`, модуль **Rendering** (3 файла). На карте модулей не зависит ни от чего. PS1-вид складывается из двух частей:

1. **Retro FX Lite** (сторонний пакет `Assets/REEBOO/RetroPsxFxLite`, свои `.asmdef`) — пикселизация и дрожание вершин;
2. **свои проходы** этого модуля — цвет (уровни + дизеринг), дымка и «тошнота».

Шейдеры `Hidden/BeerAndDragon/RetroColor` и `Hidden/BeerAndDragon/Nausea` лежат в `Assets/Game/Assets/Shaders/` (`RetroColor.shader`, `Nausea.shader`); фичи в рендереры (`PC_Renderer`, `Mobile_Renderer`) добавляет редакторный `RetroLookSetupTool` ([editor-tools.md](editor-tools.md)).

```mermaid
graph LR
  PSE["PlayerStatusEffects (Player)"] -->|Shader.SetGlobalFloat _NauseaIntensity| NauseaFeature
  Volume["DefaultVolumeProfile"] --> RetroColorVolume
  RetroColorFeature -->|VolumeManager.stack| RetroColorVolume
  subgraph "порядок в рендерере"
    NauseaFeature --> RetroFX["Retro FX Lite (REEBOO)"] --> RetroColorFeature
  end
  Tools["RetroLookSetupTool, Level*Tool (Editor)"] -.настраивают.-> RetroColorVolume
```

## NauseaFeature.cs

`ScriptableRendererFeature` «тошнота» (виски): крутит и тянет кадр шейдером `Hidden/BeerAndDragon/Nausea`. Сила — глобальное свойство `_NauseaIntensity` (`IntensityId`, 0..1), его выставляет `PlayerStatusEffects` по `Drunkenness`; при 0 проход не ставится вовсе. Вложенный `WarpPass : ScriptableRenderPass` записан на RenderGraph (`RecordRenderGraph`, `PassData`). `passEvent = AfterRenderingPostProcessing`; фича стоит **первой** в списке — до пикселизации Retro FX Lite, чтобы крупные PS1-пиксели оставались ровными. `Dispose` уничтожает материал.

## RetroColorFeature.cs

Проход для `RetroColorVolume`: дымка по глубине, квантование цвета и дизеринг по всему кадру (`Hidden/BeerAndDragon/RetroColor`). Глубину просит у URP сам (`ConfigureInput`). Тот же `renderPassEvent`, что у Retro FX Lite, но фича ниже в списке — выполняется после пикселизации. Вложенный `ColorPass` на RenderGraph, `PassData { source, depth, values, fog, fogColor }`.

## RetroColorVolume.cs

`VolumeComponent, IPostProcessComponent` с параметрами: `colourLevels` (уровней на канал), `dither` (Байер 4×4), `pixelResolution` (высота виртуального экрана для крупного дизеринга), дымка `fogMax`, `fogColor`, `fogStart`, `fogEnd`, `skyFog`, `fogSteps`. `IsActive()` — при `colourLevels > 1` или `fogMax > 0`. Значения — в `Assets/Game/Settings/DefaultVolumeProfile` (для всех сцен); редакторные инструменты уровней (`Level2Tool`, `Level3Tool`, `ForestHazeTool`, `CorridorTool`, `BoomboxBossArena`…) меняют их под уровень. Тест — `ForestHazeTests`.

**Подводный камень.** У обеих фич есть сериализуемое поле `shader`: ссылка из ассета рендерера держит шейдер в сборке. Если поле пустое, фича ищет шейдер `Shader.Find(ShaderName)`; в собранной игре `Hidden/`-шейдер без ссылки не найдётся — проход молча не ставится (`if (shader == null) return`). Обе фичи создают материал лениво (`CoreUtils.CreateEngineMaterial`) в `AddRenderPasses`.

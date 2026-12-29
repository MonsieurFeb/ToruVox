# technical_specification_1stage.md — ToruVox (Этап 1: Обновлённый)
## technical_specification_1stage.md — ToruVox (Этап 1: Сквозной скелет, Модульность и «Ходячий мир»)## 1. Цель этапа и Критерий готовности (Definition of Done)
Цель: Разорвать зависимость игровой логики от Godot, построить архитектуру «Звезда» (где в центре стоит $$Core$$ , а $$Base$$ и будущие моды подключаются как независимые плагины через граф зависимостей), поднять авторитетный цикл симуляции ($$20 TPS$$ ) в памяти и получить первую рабочую 3D-демку с кубическими чанками и рендером без джиттера.
Критерий готовности (Рабочая демка №1):

* Проект компилируется без циклических зависимостей: $$ToruVox.Core$$ не зависит от Godot; $$ToruVox.Client$$ ссылается исключительно на $$ToruVox.Core$$ (никаких ссылок на $$ToruVox.Base$$ ); $$ToruVox.Base$$ собирается в выходную папку $$mods/$$ с манифестом $$module.json$$ .
* При запуске $$Main.tscn$$ инициализируется $$ModuleLoader$$ , находит и топологически сортирует модули (загружая $$ToruVox.Base$$ как модуль №0), после чего стартует $$LocalGameSession$$ ($$20 TPS$$ ) и генерирует ландшафт из кубических чанков $$16×16×16$$ с деревьями.
* Игрок может свободно ходить (с базовой гравитацией и коллизиями) и летать по миру, ломать и ставить полные блоки по ЛКМ/ПКМ через шину команд $$IGameSession$$ .
* На экране отображается минимальный HUD (прицел, координаты игрока, FPS, текущий выбранный блок), а при отлёте на $$10 000+$$ блоков от нуля координат отсутствует джиттер геометрии.

## 2. Неизменные архитектурные правила Этапа 1

   1. Изоляция сборок и двухсторонняя модульность:
   * $$ToruVox.Core$$ ($$net10.0$$ ) — строго без $$using Godot$$ . Содержит движок симуляции, общие контракты, реестры, теги и загрузчик модулей.
      * $$ToruVox.Client$$ (Godot 4.7, $$net10.0$$ ) — ссылается только на $$ToruVox.Core$$ . Клиент ничего не знает о конкретных модулях на этапе компиляции и получает все визуальные/звуковые метаданные через реестры $$Core$$ и опциональные клиентские точки входа ($$IClientModule$$ ).
      * $$ToruVox.Base$$ ($$net10.0$$ ) — ссылается только на $$ToruVox.Core$$ . Компилируется в директорию $$mods/base/$$ с файлом $$module.json$$ . Сторонние моды и аддоны могут ссылаться на $$Core$$ , $$Base$$ и друг на друга, объявляя зависимости в $$module.json$$ .
      2. Общение только через сессию: Клиент не имеет прямой ссылки на $$WorldInstance$$ и не вызывает $$SetVoxel$$ напрямую. Все действия идут через $$IGameSession.SendCommand(IClientCommand)$$ .
   3. Запрет God-классов: Объём одного $$.cs$$ файла — строго до 300–400 строк.
   4. Единственная сцена: В $$ToruVox.Client$$ используется только $$Main.tscn$$ ($$Node3D$$ + $$Main.cs$$ ). Весь UI и 3D-объекты создаются программно.
   
## 3. Целевая структура файлов для Этапа 1

ToruVox/
├── ToruVox.sln
└── src/
    ├── ToruVox.Core/
    │   ├── ToruVox.Core.csproj
    │   ├── Math/
    │   │   ├── WorldBlockPos.cs        # long X, Y, Z + конвертация в ChunkCoord3D и локальные 0..15
    │   │   ├── WorldEntityPos.cs       # double X, Y, Z + базовая векторная математика
    │   │   └── ChunkCoord3D.cs         # int Cx, Cy, Cz
    │   ├── Registries/
    │   │   ├── Registry.cs             # Registry<T> со строковыми ключами "namespace:id" и Override
    │   │   └── TagRegistry.cs          # Группировка строковых ID по тегам (напр. "core:logs", "core:stone")
    │   ├── Blocks/
    │   │   ├── BlockDefinition.cs      # Id, IsSolid, IsOpaque, TextureKeys[6] (строковые ключи текстур)
    │   │   └── CoreBlocks.cs           # Регистрация системного блока "core:air" (ID = 0)
    │   ├── Modding/
    │   │   ├── ModuleManifest.cs       # Модель module.json (Id, Version, Dependencies, OptionalDependencies, ServerEntry, ClientEntry)
    │   │   ├── IGameModule.cs          # Серверная точка входа модуля (RegisterBlocks, RegisterTags, RegisterGenerators)
    │   │   ├── IClientModule.cs        # Опциональная клиентская точка входа модуля (RegisterClientAssets)
    │   │   └── ModuleLoader.cs         # Поиск в mods/, проверка версий, топологическая сортировка (DAG) и загрузка через AssemblyLoadContext
    │   ├── World/
    │   │   ├── Chunk3D.cs              # 16x16x16, uint[] Blocks (20 бит ID + 12 бит meta), индексация
    │   │   ├── ChunkColumn.cs          # (Cx, Cz), массив long[256] SurfaceHeightMap
    │   │   ├── ChunkSnapshot.cs        # 18x18x18 (с padding 1 блок) через ArrayPool<uint>
    │   │   └── WorldInstance.cs        # Хранилище чанков, колонн и безопасный доступ GetBlock/SetBlock
    │   ├── Physics/
    │   │   ├── VoxelHit.cs             # Результат рейкаста (Hit, BlockPos, Normal, BlockId)
    │   │   └── VoxelPhysicsEngine.cs   # Базовый AABB-коллайдер (полные кубы) + целочисленный DDA-рейкаст
    │   ├── Entities/
    │   │   └── PlayerEntity.cs         # Id, Position (WorldEntityPos), Yaw, Pitch, IsFlying, SelectedBlockId
    │   ├── API/
    │   │   ├── IWorldGenerator.cs      # GenerateColumnHeightMap + GenerateChunk
    │   │   ├── IGameSession.cs         # SendCommand, PollEvents, TryDequeueChunkSnapshot
    │   │   ├── Commands.cs             # MovePlayerCommand, BreakBlockCommand, PlaceBlockCommand, ToggleFlyCommand
    │   │   └── Events.cs               # PlayerStateEvent, BlockChangedEvent
    │   └── Session/
    │       └── LocalGameSession.cs     # Выделенный поток 20 TPS, очереди команд/событий, сборка снапшотов
    │
    ├── ToruVox.Base/
    │   ├── ToruVox.Base.csproj         # Настроен вывод сборки в выходную папку mods/base/
    │   ├── module.json                 # Манифест: id = "base", version = "1.0.0", dependencies = []
    │   ├── BaseModule.cs               # Реализация IGameModule
    │   ├── Blocks/
    │   │   └── BaseBlocks.cs           # base:dirt, base:grass, base:stone, base:sand, base:log, base:leaves + теги "core:logs"
    │   └── Generation/
    │       └── BasicTerrainGenerator.cs# Порт шумового рельефа и деревьев из старого TerrainGenerator
    │
    └── ToruVox.Client/
        ├── ToruVox.Client.csproj       # Ссылается ТОЛЬКО на ToruVox.Core
        ├── Main.tscn                   # Единственная сцена проекта
        ├── Main.cs                     # Запуск ModuleLoader, инициализация сессии, цикл _Process, лимитированная выгрузка мешей
        ├── Render/
        │   ├── CameraRelativeRoot.cs   # Камера в (0,0,0), расчёт float-смещений от double-позиции камеры
        │   ├── AtlasTilePatterns.cs    # Перенос из прототипа (генерация 16x16 пиксель-арта)
        │   ├── TextureAtlasGenerator.cs# Сборка ImageTexture атласа по строковым ключам из Registry<BlockDefinition>
        │   ├── GreedyQuadPacker.cs     # Адаптация упаковки квадов из прототипа
        │   ├── GreedyMesher3D.cs       # Жадный мешинг 16x16x16 по ChunkSnapshot 18x18x18 (только OpaquePass)
        │   └── ChunkRenderPool.cs      # Адаптация пула RenderingServer RID под 3D-координаты чанков
        ├── Player/
        │   └── ClientPlayerController.cs # Захват мыши, WASD + Space/Shift (ходьба/полёт), ЛКМ/ПКМ рейкаст
        └── UI/
            ├── UIBuilder.cs            # Базовый Fluent-билдер для Label, PanelContainer, Control
            └── DebugHud.cs             # Минимальный HUD: прицел, координаты (double), FPS, активный блок

## 4. Технические контракты и детали реализации Этапа 1## 4.1. Манифест модулей ($$module.json$$ ) и Граф зависимостей ($$ModuleLoader$$ )

* Каждый модуль в директории $$mods/<folder>/$$ сопровождается файлом $$module.json$$ :

  {
    "id": "base",
    "version": "1.0.0",
    "assembly": "ToruVox.Base.dll",
    "dependencies": [],
    "optionalDependencies": []
  }


* $$ModuleLoader$$ при инициализации:
1. Сканирует подпапки $$mods/$$ и парсит все $$module.json$$ .
   2. Проверяет наличие обязательных зависимостей ($$dependencies$$ ) и отсутствие циклических ссылок.
   3. Выполняет топологическую сортировку (алгоритм Кана), гарантируя, что модуль $$B$$ , зависящий от $$A$$ , всегда загрузится и зарегистрирует свой контент строго после $$A$$ .
   4. Загружает сборки через изолированный $$PluginLoadContext : AssemblyLoadContext$$ , разрешающий ссылки между модулями внутри $$mods/$$ .
   5. Создаёт экземпляры $$IGameModule$$ (на сервере) и опционально $$IClientModule$$ (на клиенте, если указан) и вызывает методы регистрации.
   
## 4.2. Мапинг Runtime ID, Теги и Независимый рендер

* В $$Chunk3D$$ используется массив $$uint[] Blocks = new uint[4096]$$ , где младшие 20 бит ($$voxel & 0xFFFFF$$ ) хранят $$RuntimeId$$ блока из $$Registry<BlockDefinition>$$ , а старшие 12 бит — метаданные (на Этапе 1 равны $$0$$ ).
* Блок $$"core:air"$$ всегда регистрируется первым в $$CoreBlocks$$ и гарантированно имеет $$RuntimeId = 0$$ .
* В $$BlockDefinition$$ текстуры задаются не числовыми индексами, а строковыми ключами $$string[] TextureKeys$$ (6 элементов для 6 граней, например $$["base:grass_top", "base:dirt", "base:grass_side", ...]$$ ).
* При старте $$ToruVox.Client$$ проходит по всем зарегистрированным в $$Core$$ блокам, собирает уникальные $$TextureKeys$$ , генерирует для них тайлы через $$TextureAtlasGenerator$$ / $$AtlasTilePatterns$$ (или загружает текстуры из папки ресурсов модуля) и строит плоский массив-справочник $$BlockVisualData[]$$ по $$RuntimeId$$ . Таким образом клиент рендерит любые блоки из $$Base$$ и будущих модов, не имея на них ссылок при компиляции.

## 4.3. Конвейер чанков и Снапшотов ($$18 × 18 × 18$$ )

   1. При движении игрока $$LocalGameSession$$ определяет радиус загрузки вокруг $$ChunkCoord3D$$ игрока ($$4$$ чанка по горизонтали и $$3$$ чанка по вертикали).
   2. Если $$ChunkColumn (Cx, Cz)$$ ещё не существует — вызывается активный $$IWorldGenerator.GenerateColumnHeightMap$$ , заполняющий $$long[256] SurfaceHeightMap$$ .
   3. Если $$Chunk3D (Cx, Cy, Cz)$$ не существует — вызывается $$IWorldGenerator.GenerateChunk$$ .
   4. Как только сам чанк и все 26 его соседей (включая диагональных по углам для будущего AO) сгенерированы или изменены, сервер формирует $$ChunkSnapshot$$ :
   * Арендует буфер $$uint[] paddedBlocks = ArrayPool<uint>.Shared.Rent(5832)$$ ($$18 × 18 × 18$$ ).
      * Копирует центр $$16×16×16$$ и 1-воксельные срезы от соседей.
      * Кладёт снапшот в $$ConcurrentQueue<ChunkSnapshot>$$ для клиента.
      5. $$Main.cs$$ в $$_Process$$ забирает готовые снапшоты, отправляет их в $$Task.Run$$ ($$GreedyMesher3D$$ ), после завершения возвращает массив в $$ArrayPool<uint>.Shared.Return(paddedBlocks)$$ и применяет готовые вершины в $$ChunkRenderPool$$ с лимитом 2–4 чанка за кадр.
   
## 4.4. Сетевой цикл $$LocalGameSession$$ ($$20 TPS$$ )

* Запускается в отдельном $$Thread$$ с шагом $$50 мс$$ ($$Stopwatch$$ ).
* Начало тика: Вычитывает все команды из $$ConcurrentQueue<IClientCommand>$$ :
* $$MovePlayerCommand(WorldEntityPos TargetPos, float Yaw, float Pitch)$$ — проверяет валидность перемещения через $$VoxelPhysicsEngine$$ .
   * $$BreakBlockCommand(WorldBlockPos Pos)$$ — заменяет блок на $$core:air$$ , пересобирает снапшоты затронутого чанка (и соседних, если блок на границе $$0$$ или $$15$$ ), отправляет $$BlockChangedEvent$$ .
   * $$PlaceBlockCommand(WorldBlockPos Pos, uint RuntimeBlockId)$$ — проверяет, что AABB игрока не пересекается с $$Pos$$ , ставит блок, обновляет снапшоты, отправляет $$BlockChangedEvent$$ .
   * $$ToggleFlyCommand()$$ — переключает $$PlayerEntity.IsFlying$$ .
   
## 4.5. Перенос кода из прототипа ($$ARCHITECTURE.md$$ )
При реализации Этапа 1 не писать с нуля, а перенести и адаптировать следующие модули из существующего прототипа:

* $$AtlasTilePatterns.cs$$ — перенести без изменений логики рисования.
* $$TextureAtlasGenerator.cs$$ — адаптировать под сборку атласа по строковым ключам $$TextureKeys$$ из $$BlockDefinition$$ .
* $$GreedyQuadPacker.cs$$ и $$ChunkMesher.cs$$ — перенести математику жадного мешинга и упаковки вершин, заменив константу высоты $$64$$ на $$16$$ и чтение границ $$ChunkNeighbors$$ на единый индексатор $$ChunkSnapshot$$ ($$18×18×18$$ ).
* $$ChunkRenderPool.cs$$ — перенести логику работы с $$RenderingServer$$ RID, заменив ключ словаря с $$Vector2I$$ на $$ChunkCoord3D$$ и обновляя позиции инстансов относительно $$CameraRelativeRoot$$ .
* $$TerrainGenerator.cs$$ — перенести 2D-шум рельефа в $$BasicTerrainGenerator$$ (внутри $$ToruVox.Base$$ ), адаптировав заполнение вокселей под произвольную Y-координату чанка ($$worldY = Cy * 16 + ly$$ ).

## 5. План проверки (Чек-лист приёмки Этапа 1)

   1. [ ] Сборка $$dotnet build ToruVox.sln$$ проходит успешно; в $$ToruVox.Core.csproj$$ нет зависимостей от Godot, а в $$ToruVox.Client.csproj$$ нет $$ProjectReference$$ на $$ToruVox.Base$$ .
   2. [ ] $$ToruVox.Base.dll$$ и $$module.json$$ автоматически копируются при сборке в папку $$mods/base/$$ и динамически загружаются через $$ModuleLoader$$ .
   3. [ ] Тестовый пустой мод-заглушка с зависимостью $$["base"]$$ в $$module.json$$ загружается строго после $$ToruVox.Base$$ и может зарегистрировать новый блок или переопределить существующий.
   4. [ ] При запуске игры спавн игрока происходит строго над поверхностью ($$SurfaceHeightMap + 2$$ ), игрок может ходить по холмам, летать, ломать и ставить блоки без дыр на стыках чанков по всем трём осям ($$X, Y, Z$$ ).
   5. [ ] При телепортации игрока на координаты $$(100 000, 100, 100 000)$$ мир продолжает генерироваться, а меши рендерятся плавно без дрожания вершин.
   


using System.Reflection;
using System.Text.Json;
using System.Runtime.Loader;

namespace ToruVox.Core.Modding;

// Loaded mod container holding manifest, Assembly, and entry point instances
public sealed class LoadedModule
{
    public ModuleManifest Manifest { get; }
    public Assembly Assembly { get; }
    public IGameModule? ServerModule { get; }
    public IClientModule? ClientModule { get; }

    public LoadedModule(
        ModuleManifest manifest,
        Assembly assembly,
        IGameModule? serverModule,
        IClientModule? clientModule)
    {
        Manifest = manifest;
        Assembly = assembly;
        ServerModule = serverModule;
        ClientModule = clientModule;
    }
}

// Discovers mods/, resolves dependency order (Kahn's algorithm), and loads assemblies via AssemblyLoadContext
public static class ModuleLoader
{
    public static IReadOnlyList<LoadedModule> LoadAll(string modsRootDirectory)
    {
        if (!Directory.Exists(modsRootDirectory))
        {
            return Array.Empty<LoadedModule>();
        }

        var manifests = new List<ModuleManifest>();
        var manifestFiles = Directory.GetFiles(modsRootDirectory, "module.json", SearchOption.AllDirectories);
        
        foreach (var manifestFile in manifestFiles)
        {
            var directoryPath = Path.GetDirectoryName(manifestFile)!;
            var json = File.ReadAllText(manifestFile);
            var manifest = JsonSerializer.Deserialize<ModuleManifest>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            })!;
            manifest.DirectoryPath = directoryPath;
            manifests.Add(manifest);
        }

        // Проверка зависимостей
        foreach (var manifest in manifests)
        {
            foreach (var dependency in manifest.Dependencies)
            {
                if (!manifests.Any(m => m.Id == dependency))
                {
                    throw new InvalidOperationException($"Module '{manifest.Id}' depends on '{dependency}', but it is not found.");
                }
            }
        }

        // Топологическая сортировка
        var sortedManifests = TopologicalSort(manifests);
        
        var loadedModules = new List<LoadedModule>();
        var assemblyPaths = new Dictionary<string, string>();
        
        // Собираем все пути к сборкам
        foreach (var manifest in sortedManifests)
        {
            var assemblyPath = Path.Combine(manifest.DirectoryPath, manifest.Assembly);
            if (File.Exists(assemblyPath))
            {
                assemblyPaths[manifest.Id] = assemblyPath;
            }
        }

        // Загружаем модули
        foreach (var manifest in sortedManifests)
        {
            var assemblyLoadContext = new PluginLoadContext(assemblyPaths);
            var assembly = assemblyLoadContext.LoadFromAssemblyPath(assemblyPaths[manifest.Id]);
            
            IGameModule? serverModule = null;
            IClientModule? clientModule = null;
            
            foreach (var type in assembly.GetTypes())
            {
                if (typeof(IGameModule).IsAssignableFrom(type) && !type.IsInterface)
                {
                    serverModule = (IGameModule)Activator.CreateInstance(type)!;
                }
                
                if (typeof(IClientModule).IsAssignableFrom(type) && !type.IsInterface)
                {
                    clientModule = (IClientModule)Activator.CreateInstance(type)!;
                }
            }
            
            loadedModules.Add(new LoadedModule(manifest, assembly, serverModule, clientModule));
        }

        return loadedModules;
    }

    private static List<ModuleManifest> TopologicalSort(List<ModuleManifest> manifests)
    {
        var graph = new Dictionary<string, ModuleManifest>();
        var inDegree = new Dictionary<string, int>();
        var queue = new Queue<string>();
        var sorted = new List<ModuleManifest>();

        // Инициализация графа
        foreach (var manifest in manifests)
        {
            graph[manifest.Id] = manifest;
            inDegree[manifest.Id] = 0;
        }

        // Подсчет входящих степеней
        foreach (var manifest in manifests)
        {
            var allDependencies = new List<string>();
            allDependencies.AddRange(manifest.Dependencies);
            allDependencies.AddRange(manifest.OptionalDependencies);

            foreach (var dependency in allDependencies)
            {
                if (graph.ContainsKey(dependency))
                {
                    inDegree[dependency]++;
                }
            }
        }

        // Добавление узлов без входящих ребер в очередь
        foreach (var kvp in inDegree)
        {
            if (kvp.Value == 0)
            {
                queue.Enqueue(kvp.Key);
            }
        }

        // Топологическая сортировка
        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();
            var currentManifest = graph[currentId];
            sorted.Add(currentManifest);

            var allDependencies = new List<string>();
            allDependencies.AddRange(currentManifest.Dependencies);
            allDependencies.AddRange(currentManifest.OptionalDependencies);

            foreach (var dependency in allDependencies)
            {
                if (graph.ContainsKey(dependency))
                {
                    inDegree[dependency]--;
                    if (inDegree[dependency] == 0)
                    {
                        queue.Enqueue(dependency);
                    }
                }
            }
        }

        // Проверка циклов
        if (sorted.Count != manifests.Count)
        {
            throw new InvalidOperationException("Circular dependency detected in modules.");
        }

        return sorted;
    }

    private sealed class PluginLoadContext : AssemblyLoadContext
    {
        private readonly Dictionary<string, string> _assemblyPaths;

        public PluginLoadContext(Dictionary<string, string> assemblyPaths) : base(isCollectible: true)
        {
            _assemblyPaths = assemblyPaths;
        }

        protected override Assembly? Load(AssemblyName name)
        {
            if (name.Name == "ToruVox.Core")
            {
                return typeof(IGameModule).Assembly;
            }

            if (_assemblyPaths.TryGetValue(name.Name!, out var assemblyPath))
            {
                return LoadFromAssemblyPath(assemblyPath);
            }

            return null;
        }
    }
}
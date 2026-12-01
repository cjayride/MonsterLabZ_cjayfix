using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Security.Cryptography;
using System.Text;

if (args.Length > 0 && args[0] == "dump-game")
{
    DumpGame(args.Length > 1 ? args[1] : @"D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed\assembly_valheim.dll");
    return;
}

if (args.Length > 0 && args[0] == "dump")
{
    Dump(args.Length > 1 ? args[1] : DefaultDll());
    return;
}

if (args.Length > 0 && args[0] == "check")
{
    var rest = args.Skip(1).ToArray();
    bool verbose = rest.Any(a => a == "-v" || a == "--verbose");
    Check(
        rest.FirstOrDefault(a => !a.StartsWith("-")) ?? DefaultDll(),
        @"D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed\assembly_valheim.dll",
        verbose);
    return;
}

if (args.Length > 0 && args[0] == "hotspots")
{
    Hotspots(args.Length > 1 ? args[1] : DefaultDll());
    return;
}

if (args.Length > 0 && args[0] == "il")
{
    DumpIl(
        args.Length > 1 ? args[1] : "MonsterLabZ.Ship.FixedUpdate",
        args.Length > 2 ? args[2] : DefaultDll());
    return;
}

var dll = args.Length > 0 ? args[0] : DefaultDll();
var game = args.Length > 1 ? args[1] : @"D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed\assembly_valheim.dll";
var output = args.Length > 2 ? args[2] : DefaultDll();
var version = args.Length > 3 ? args[3] : "3.0.20";

var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetDirectoryName(game)!);
resolver.AddSearchDirectory(Path.GetDirectoryName(dll)!);
resolver.AddSearchDirectory(@"D:\SteamLibrary\steamapps\common\Valheim\BepInEx\core");
var mod = AssemblyDefinition.ReadAssembly(dll, new ReaderParameters { AssemblyResolver = resolver, ReadWrite = false, InMemory = true });

PatchHover(mod);
PatchEffectList(mod, game);
PatchVersion(mod, version);
PatchDefaultBiomes(mod);
PatchSpiderCaveDistance(mod);
PatchPerformance(mod, game);
PatchBoatCrewLevels(mod, game);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
var temp = output + ".tmp";
mod.Write(temp);
File.Copy(temp, output, true);
File.Delete(temp);
Console.WriteLine($"Wrote {output} ({version})");

static string DefaultDll()
{
    return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "MonsterLabZ.dll"));
}

static void Check(string dll, string game, bool verbose)
{
    var managed = Path.GetDirectoryName(game)!;
    var modResolver = new DefaultAssemblyResolver();
    modResolver.AddSearchDirectory(managed);
    modResolver.AddSearchDirectory(Path.GetDirectoryName(dll)!);
    // Framework assemblies (BepInEx / Harmony) live outside the game folder.
    foreach (var dir in FrameworkSearchDirs())
        if (Directory.Exists(dir)) modResolver.AddSearchDirectory(dir);

    var gameResolver = new DefaultAssemblyResolver();
    gameResolver.AddSearchDirectory(managed);

    var mod = AssemblyDefinition.ReadAssembly(dll, new ReaderParameters { AssemblyResolver = modResolver, InMemory = true });
    var gameAsm = AssemblyDefinition.ReadAssembly(game, new ReaderParameters { AssemblyResolver = gameResolver, InMemory = true });

    Console.WriteLine("Mod      : " + mod.Name.FullName);
    Console.WriteLine("Game file: " + gameAsm.MainModule.FileName);
    Console.WriteLine("Game mvid: " + Convert.ToHexString(MD5.HashData(File.ReadAllBytes(game))).ToLowerInvariant());
    Console.WriteLine();

    // ---- 1. Reference resolution: every type/member the mod touches must exist in the installed game.
    var broken = new List<string>();
    var externalUnresolved = new SortedSet<string>();
    int checkedCount = 0;
    var seen = new HashSet<string>();

    void Report(MemberReference? mr, string context)
    {
        if (mr == null) return;
        TypeReference decl = mr switch
        {
            TypeReference tr => tr,
            MethodReference m => m.DeclaringType,
            FieldReference f => f.DeclaringType,
            _ => null!
        };
        if (decl == null) return;
        // Generic type/method parameters are not assembly-scoped members.
        if (decl is GenericParameter) return;
        var key = context + "|" + mr.FullName;
        if (!seen.Add(key)) return;
        checkedCount++;
        TypeDefinition? td = null;
        try { td = decl.Resolve(); } catch { td = null; }
        if (td == null)
        {
            // Only a game-side reference failing to resolve is a compatibility problem.
            var scope = SafeScope(decl);
            if (IsGameScope(scope))
                broken.Add($"TYPE  {context}: {decl.FullName}");
            else if (verbose)
                externalUnresolved.Add($"{scope}: {decl.FullName}");
            return;
        }
        if (td.Module.Assembly != gameAsm) return;
        if (mr is MethodReference cm)
        {
            if (cm.Name == ".ctor" || cm.Name == ".cctor") return;
            bool found = td.Methods.Any(x => x.Name == cm.Name
                && x.Parameters.Count == cm.Parameters.Count
                && ParametersMatch(x.Parameters, cm.Parameters));
            if (!found)
                found = InheritsForMethod(td, cm);
            if (!found)
                broken.Add($"METHOD {context}: {td.FullName}::{cm.Name}({string.Join(",", cm.Parameters.Select(p => p.ParameterType.Name))})");
        }
        else if (mr is FieldReference cf)
        {
            var t = td;
            bool found = false;
            while (t != null)
            {
                if (t.Fields.Any(x => x.Name == cf.Name)) { found = true; break; }
                if (t.BaseType == null) break;
                try { t = t.BaseType.Resolve(); } catch { break; }
            }
            if (!found)
                broken.Add($"FIELD {context}: {td.FullName}::{cf.Name}");
        }
    }

    foreach (var t in mod.MainModule.GetTypes())
    {
        foreach (var m in t.Methods)
        {
            if (m.Body == null) continue;
            var ctx = $"{t.FullName}.{m.Name}";
            foreach (var i in m.Body.Instructions)
            {
                if (i.Operand is MethodReference mref) Report(mref, ctx);
                else if (i.Operand is FieldReference fref) Report(fref, ctx);
                else if (i.Operand is TypeReference tref) Report(tref, ctx);
            }
            foreach (var eh in m.Body.ExceptionHandlers)
                Report(eh.CatchType, ctx);
        }
        foreach (var f in t.Fields) Report(f.FieldType, t.FullName);
        foreach (var p in t.Properties) Report(p.PropertyType, t.FullName);
        foreach (var a in t.CustomAttributes) Report(a.AttributeType, t.FullName);
    }

    Console.WriteLine($"[1/4] Game references resolved: {checkedCount - broken.Count}/{checkedCount}");
    foreach (var b in broken.Distinct().OrderBy(x => x)) Console.WriteLine("  MISSING " + b);

    // ---- 2. VTable: mod types deriving from game types must implement every interface member.
    //      This is the "VTable setup of type X failed" crash class (ML_PlantGrow / GetHoverOffset).
    var vtableIssues = new List<string>();
    foreach (var t in mod.MainModule.GetTypes())
    {
        if (t.IsAbstract || t.BaseType == null) continue;
        TypeDefinition? baseTd;
        try { baseTd = t.BaseType.Resolve(); } catch { continue; }
        if (baseTd == null || baseTd.Module.Assembly != gameAsm) continue;

        var gameInterfaces = new List<MethodReference>();
        var bt = baseTd;
        while (bt != null && bt.Module.Assembly == gameAsm)
        {
            foreach (var iface in bt.Interfaces)
            {
                TypeDefinition? id = null;
                try { id = iface.InterfaceType.Resolve(); } catch { }
                if (id == null) continue;
                foreach (var im in id.Methods)
                {
                    var ir = new MethodReference(im.Name, im.ReturnType, iface.InterfaceType)
                    {
                        HasThis = im.HasThis,
                        ExplicitThis = im.ExplicitThis,
                        CallingConvention = im.CallingConvention
                    };
                    foreach (var p in im.Parameters) ir.Parameters.Add(new ParameterDefinition(p.ParameterType));
                    gameInterfaces.Add(ir);
                }
            }
            if (bt.BaseType == null) break;
            try { bt = bt.BaseType.Resolve(); } catch { break; }
        }

        foreach (var im in gameInterfaces)
        {
            bool impl = false;
            var ct = t;
            while (ct != null)
            {
                if (ct.Methods.Any(x => x.Name == im.Name && x.Parameters.Count == im.Parameters.Count)) { impl = true; break; }
                if (ct.BaseType == null) break;
                try { ct = ct.BaseType.Resolve(); } catch { break; }
            }
            if (!impl) vtableIssues.Add($"{t.FullName} : {baseTd.Name} -> {im.DeclaringType.Name}.{im.Name} not implemented");
        }
    }
    Console.WriteLine($"[2/4] VTable / interface coverage: {(vtableIssues.Count == 0 ? "OK" : vtableIssues.Count + " issue(s)")}");
    foreach (var v in vtableIssues) Console.WriteLine("  VTABLE  " + v);

    // ---- 3. Patches the build applies: confirm their targets are still shaped as expected.
    Console.WriteLine("[3/4] Patch prerequisites:");
    var effectList = gameAsm.MainModule.Types.FirstOrDefault(t => t.Name == "EffectList");
    var create6 = effectList?.Methods.FirstOrDefault(m => m.Name == "Create" && m.Parameters.Count == 6);
    Console.WriteLine("  EffectList.Create(6-arg): " + (create6 == null ? "MISSING" : create6.FullName));
    var zdoidNone = gameAsm.MainModule.Types.FirstOrDefault(t => t.Name == "ZDOID")?.Fields.FirstOrDefault(f => f.Name == "None");
    Console.WriteLine("  ZDOID.None field        : " + (zdoidNone == null ? "MISSING" : "present"));
    var hoverOffset = gameAsm.MainModule.Types.FirstOrDefault(t => t.Name == "Hoverable")?.Methods.FirstOrDefault(m => m.Name == "GetHoverOffset");
    Console.WriteLine("  Hoverable.GetHoverOffset: " + (hoverOffset == null ? "MISSING" : "present"));
    var plantGrow = mod.MainModule.Types.FirstOrDefault(t => t.Name == "ML_PlantGrow");
    Console.WriteLine("  ML_PlantGrow present    : " + (plantGrow != null));

    // ---- 4. Per-frame cost: types with a Unity Update/FixedUpdate/LateUpdate callback.
    Console.WriteLine("[4/4] Per-frame callbacks in mod:");
    var perFrame = new List<string>();
    foreach (var t in mod.MainModule.GetTypes())
    {
        foreach (var m in t.Methods)
        {
            if (m.Name is "Update" or "FixedUpdate" or "LateUpdate")
            {
                int ilSize = m.Body?.CodeSize ?? 0;
                int calls = m.Body?.Instructions.Count(x => x.OpCode == OpCodes.Call || x.OpCode == OpCodes.Callvirt) ?? 0;
                perFrame.Add($"{t.FullName}.{m.Name} il={ilSize}B calls={calls}");
            }
        }
    }
    foreach (var p in perFrame.OrderBy(x => x)) Console.WriteLine("  TICK " + p);
    if (perFrame.Count == 0) Console.WriteLine("  (none)");

    if (verbose)
    {
        Console.WriteLine();
        Console.WriteLine("---- game-facing method signatures used by mod ----");
        var sigs = new SortedSet<string>();
        foreach (var t in mod.MainModule.GetTypes())
            foreach (var m in t.Methods.Where(x => x.Body != null))
                foreach (var i in m.Body.Instructions)
                    if (i.Operand is MethodReference mr && mr.DeclaringType.Scope?.Name == "assembly_valheim")
                        sigs.Add($"{mr.DeclaringType.Name}.{mr.Name}({string.Join(",", mr.Parameters.Select(p => p.ParameterType.Name))})");
        foreach (var s in sigs) Console.WriteLine("  " + s);
        Console.WriteLine();
        Console.WriteLine($"---- external references not resolvable locally: {externalUnresolved.Count} ----");
        foreach (var e in externalUnresolved) Console.WriteLine("  ext " + e);
    }

    Console.WriteLine();
    Console.WriteLine(broken.Count == 0 && vtableIssues.Count == 0 && create6 != null
        ? "RESULT: COMPATIBLE with the installed Valheim build."
        : "RESULT: INCOMPATIBLE / needs patch work (see MISSING + VTABLE lines).");
    Environment.Exit(broken.Count == 0 && vtableIssues.Count == 0 && create6 != null ? 0 : 2);
}

static IEnumerable<string> FrameworkSearchDirs()
{
    yield return @"D:\SteamLibrary\steamapps\common\Valheim\BepInEx\core";
    yield return @"D:\AI-Agent-Projects\cjaycraft\BepInEx\core";
    yield return @"D:\AI-Agent-Projects\Mods\libs";
    foreach (var cache in new[] { @"C:\Users\cjrob\AppData\Roaming\com.kesomannen.gale\cache\denikson-BepInExPack_Valheim" })
    {
        if (!Directory.Exists(cache)) continue;
        foreach (var v in Directory.EnumerateDirectories(cache).OrderByDescending(x => x))
        {
            var core = Path.Combine(v, "BepInEx", "core");
            if (Directory.Exists(core)) yield return core;
        }
    }
    var profiles = @"C:\Users\cjrob\AppData\Roaming\com.kesomannen.gale\valheim\profiles";
    if (Directory.Exists(profiles))
        foreach (var p in Directory.EnumerateDirectories(profiles))
        {
            var core = Path.Combine(p, "BepInEx", "core");
            if (Directory.Exists(core)) yield return core;
            var plugins = Path.Combine(p, "BepInEx", "plugins");
            if (Directory.Exists(plugins)) yield return plugins;
        }
}

static bool IsGameScope(string? scope)
{
    if (string.IsNullOrEmpty(scope)) return false;
    return scope.Equals("assembly_valheim", StringComparison.OrdinalIgnoreCase)
        || scope.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase)
        || scope.Equals("netstandard", StringComparison.OrdinalIgnoreCase)
        || scope.Equals("mscorlib", StringComparison.OrdinalIgnoreCase);
}

static string? SafeScope(TypeReference t)
{
    try
    {
        var s = t.Scope;
        if (s is AssemblyNameReference an) return an.Name;
        if (s is ModuleDefinition md) return md.Name;
        return s?.Name;
    }
    catch { return null; }
}

static bool ParametersMatch(Mono.Collections.Generic.Collection<ParameterDefinition> a, Mono.Collections.Generic.Collection<ParameterDefinition> b)
{
    if (a.Count != b.Count) return false;
    for (int i = 0; i < a.Count; i++)
        if (!string.Equals(FullName(a[i].ParameterType), FullName(b[i].ParameterType), StringComparison.Ordinal))
            return false;
    return true;
}

static string FullName(TypeReference t)
{
    try { return t.FullName; } catch { return t.Name; }
}

static bool InheritsForMethod(TypeDefinition td, MethodReference cm)
{
    // The member may live on a base class in the game assembly.
    var t = td;
    while (t != null)
    {
        if (t.Methods.Any(x => x.Name == cm.Name && x.Parameters.Count == cm.Parameters.Count))
            return true;
        if (t.BaseType == null) break;
        try { t = t.BaseType.Resolve(); } catch { break; }
    }
    return false;
}

static int WeightFor(string type, string name)
{
    // Rough per-invocation cost weights for Unity/Valheim APIs, tuned for
    // "runs every frame" contexts (allocations and scene queries dominate).
    if (type is "Debug" && name is "Log" or "LogWarning" or "LogError" or "LogAssertion" or ".LogWarning" or ".LogError")
        return 9;
    if (type is "Object" && name is "FindObjectOfType" or "FindObjectsOfType" or "FindObjectsOfTypeAll")
        return 12;
    if (type.StartsWith("GameObject") && name is "Find" or "FindWithTag" or "FindWithType"
        || name is "FindGameObjectsWithTag" or "FindGameObjectWithTag")
        return 11;
    if (type is "Resources" && name.StartsWith("Load"))
        return 12;
    if (name is "Instantiate" or "InstantiateAsync")
        return 10;
    if (name is "RaycastAll" or "SphereCastAll" or "CapsuleCastAll" or "OverlapSphereNonAlloc" && false)
        return 10;
    if (type is "Physics" && name.EndsWith("All"))
        return 10;
    if (name is "GetComponentsInChildren" or "GetComponentInChildren" or "GetComponentsInParent")
        return 7;
    if (name is "GetComponent" or "GetComponents")
        return 6;
    if (type is "Transform" && name is "Find")
        return 6;
    if (type is "Physics" && (name.StartsWith("Raycast") || name.StartsWith("Overlap") || name.EndsWith("Cast")))
        return 4;
    if (name.StartsWith("System.Linq") || type.Contains("Enumerable") || type.Contains("Queryable"))
        return 5;
    if (name is "Concat" or "Format" && type is "String")
        return 5;
    if (type is "String" && name is "op_Addition")
        return 4;
    if (name is "get_main" && type is "Camera")
        return 3;
    if (name is "get_scene" or "GetSceneByName" or "GetSceneAt")
        return 4;
    if (name is "Invoke" or "InvokeRepeating" or "StartCoroutine")
        return 2;
    if (type is "ZNetScene" && name is "FindPrefab" or "GetPrefab")
        return 4;
    if (type is "ObjectDB" && name is "GetObjects" or "GetUniqueData" or "GetObject")
        return 4;
    return 1;
}

static bool IsTickerName(string name) =>
    name is "Update" or "FixedUpdate" or "LateUpdate"
        or "OnCollisionEnter" or "OnCollisionStay" or "OnCollisionExit"
        or "OnTriggerEnter" or "OnTriggerStay" or "OnTriggerExit"
        or "OnEnable" or "OnParticleUpdateJobScheduled"
        or "OnGUI" or "OnRenderImage" or "OnPreRender";

static bool IsLoadName(string name) =>
    name is "Awake" or "Start" or "Initialize" or "Init" or ".cctor";

static void Hotspots(string dll)
{
    var managed = @"D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed";
    var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(managed);
    resolver.AddSearchDirectory(Path.GetDirectoryName(dll)!);
    foreach (var dir in FrameworkSearchDirs())
        if (Directory.Exists(dir)) resolver.AddSearchDirectory(dir);

    var mod = AssemblyDefinition.ReadAssembly(dll, new ReaderParameters { AssemblyResolver = resolver, InMemory = true });

    var scored = new List<(int score, string label, List<(string api, int cost, string via)> hits)>();

    foreach (var t in mod.MainModule.GetTypes())
    {
        foreach (var m in t.Methods)
        {
            if (m.Body == null) continue;
            bool ticker = IsTickerName(m.Name);
            bool load = IsLoadName(m.Name);
            if (!ticker && !load) continue;

            // Direct calls only for triggers (they are event-driven, not per-frame loops).
            bool transitive = m.Name is "Update" or "FixedUpdate" or "LateUpdate" || load;

            var agg = new Dictionary<string, (int weight, int hits, string via)>();
            var visits = new HashSet<MethodDefinition>(ReferenceEqualityComparer.Instance);
            var queue = new Queue<(MethodDefinition md, int depth)>();
            queue.Enqueue((m, 0));
            visits.Add(m);
            int allocs = 0, boxes = 0, strings = 0, calls = 0;

            while (queue.Count > 0)
            {
                var (md, depth) = queue.Dequeue();
                if (md.Body == null) continue;
                foreach (var i in md.Body.Instructions)
                {
                    if (i.OpCode == OpCodes.Newobj) allocs++;
                    else if (i.OpCode == OpCodes.Box) boxes++;
                    else if (i.OpCode == OpCodes.Ldstr) strings++;

                    if (i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt) continue;
                    var mr = (MethodReference)i.Operand;
                    calls++;
                    string typeName = mr.DeclaringType.Name;
                    int w = WeightFor(typeName, mr.Name);
                    string owner = $"{typeName}.{mr.Name}";

                    MethodDefinition? resolved = null;
                    try { resolved = mr.Resolve(); } catch { }
                    bool internalCall = resolved != null
                        && !resolved.IsAbstract
                        && resolved.Body != null
                        && resolved.Module.Assembly == mod
                        && resolved.DeclaringType.FullName != "System.Object";

                    if (w >= 2)
                    {
                        var key = owner + "|" + (depth == 0 ? "direct" : "via " + md.DeclaringType.Name + "." + md.Name);
                        if (agg.TryGetValue(key, out var cur)) agg[key] = (cur.weight, cur.hits + 1, cur.via);
                        else agg[key] = (w, 1, depth == 0 ? "direct" : "via " + md.DeclaringType.Name + "." + md.Name + " (d" + depth + ")");
                    }

                    if (transitive && internalCall && depth < 3 && visits.Add(resolved!))
                        queue.Enqueue((resolved!, depth + 1));
                }
            }

            int score = agg.Values.Sum(x => x.weight * x.hits) + allocs * 2 + boxes * 4 + strings;
            string kind = ticker ? (m.Name == "FixedUpdate" ? "FIXEDUPDATE" : m.Name) : "LOAD:" + m.Name;
            string label = $"{t.FullName}.{m.Name} [{kind}] il={m.Body.CodeSize}B calls={calls} allocs={allocs} boxes={boxes} strings={strings}";
            scored.Add((score, label, agg.OrderByDescending(x => x.Value.weight * x.Value.hits)
                .Select(x => (x.Key.Split('|')[0], x.Value.weight * x.Value.hits, x.Value.via))
                .ToList()));
        }
    }

    Console.WriteLine("Hot-path audit: " + dll);
    Console.WriteLine("Per-frame + load-path methods, ranked by estimated cost score.\n");
    foreach (var (score, label, hits) in scored.OrderByDescending(x => x.score).Take(30))
    {
        Console.WriteLine($"score {score,5}  {label}");
        foreach (var (api, cost, via) in hits.Take(8))
            Console.WriteLine($"           {cost,4}  {api}  [{via}]");
    }
    Console.WriteLine("\nLegend: weight = per-call cost class (12 scene/asset search, 9 Debug.Log, 6 GetComponent, 5 string/LINQ alloc, 4 physics query, 2+ allocation).");
}

static void DumpIl(string typeDotMethod, string dll)
{
    var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(@"D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed");
    resolver.AddSearchDirectory(@"D:\SteamLibrary\steamapps\common\Valheim\BepInEx\core");
    resolver.AddSearchDirectory(Path.GetDirectoryName(dll)!);
    foreach (var dir in FrameworkSearchDirs())
        if (Directory.Exists(dir)) resolver.AddSearchDirectory(dir);
    var mod = AssemblyDefinition.ReadAssembly(dll, new ReaderParameters { AssemblyResolver = resolver, InMemory = true });
    int lastDot = typeDotMethod.LastIndexOf('.');
    string typeName = typeDotMethod[..lastDot];
    string methodName = typeDotMethod[(lastDot + 1)..];
    var types = mod.MainModule.GetTypes().Where(t => t.FullName == typeName || t.Name == typeName).ToList();
    if (types.Count == 0)
    {
        Console.WriteLine("No type " + typeName);
        return;
    }
    foreach (var t in types)
        foreach (var m in t.Methods.Where(x => x.Name == methodName && x.Body != null))
        {
            Console.WriteLine($"--- {t.FullName}.{m.Name}({string.Join(",", m.Parameters.Select(p => p.ParameterType.Name))}) il={m.Body.CodeSize} ---");
            foreach (var i in m.Body.Instructions)
                Console.WriteLine($"  {i.Offset,4:X}  {i.OpCode.Name,-12} {i.Operand}");
        }
}

static void DumpGame(string game)
{
    var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(Path.GetDirectoryName(game)!);
    var asm = AssemblyDefinition.ReadAssembly(game, new ReaderParameters { AssemblyResolver = resolver, InMemory = true });
    Console.WriteLine(asm.Name.FullName);
    var hover = asm.MainModule.Types.First(t => t.Name == "Hoverable");
    foreach (var m in hover.Methods)
        Console.WriteLine("Hoverable " + m.FullName);
    var biome = asm.MainModule.GetType("Heightmap").NestedTypes.First(t => t.Name == "Biome");
    foreach (var f in biome.Fields.Where(x => x.HasConstant))
        Console.WriteLine("Biome " + f.Name + "=" + f.Constant);
    var ch = asm.MainModule.GetType("Character");
    if (ch != null)
    {
        foreach (var m in ch.Methods.Where(x => x.Name.IndexOf("Level", StringComparison.OrdinalIgnoreCase) >= 0))
            Console.WriteLine("CHAR " + m.FullName);
        foreach (var f in ch.Fields.Where(x => x.Name.IndexOf("level", StringComparison.OrdinalIgnoreCase) >= 0 || x.Name.IndexOf("star", StringComparison.OrdinalIgnoreCase) >= 0 || x.Name.IndexOf("health", StringComparison.OrdinalIgnoreCase) >= 0))
            Console.WriteLine("CHARFIELD " + f.FieldType.Name + " " + f.Name);
    }
}

static void Dump(string dll)
{
    var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(@"D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed");
    resolver.AddSearchDirectory(@"D:\SteamLibrary\steamapps\common\Valheim\BepInEx\core");
    resolver.AddSearchDirectory(Path.GetDirectoryName(dll)!);
    var mod = AssemblyDefinition.ReadAssembly(dll, new ReaderParameters { AssemblyResolver = resolver, InMemory = true });
    Console.WriteLine("Assembly " + mod.Name.FullName);
    var weather = mod.MainModule.GetType("CreatureManager.Weather");
    if (weather != null)
        foreach (var f in weather.Fields.Where(x => x.HasConstant))
            Console.WriteLine("WEATHER " + f.Name + "=" + f.Constant);
    var gkey = mod.MainModule.GetType("CreatureManager.GlobalKey");
    if (gkey != null)
        foreach (var f in gkey.Fields.Where(x => x.HasConstant))
            Console.WriteLine("GKEY " + f.Name + "=" + f.Constant);
    var stime = mod.MainModule.GetType("CreatureManager.SpawnTime");
    if (stime != null)
        foreach (var f in stime.Fields.Where(x => x.HasConstant))
            Console.WriteLine("SPAWNTIME " + f.Name + "=" + f.Constant);
    var sarea = mod.MainModule.GetType("CreatureManager.SpawnArea");
    if (sarea != null)
        foreach (var f in sarea.Fields.Where(x => x.HasConstant))
            Console.WriteLine("SPAWNAREA " + f.Name + "=" + f.Constant);
    foreach (var a in mod.MainModule.Assembly.CustomAttributes)
        Console.WriteLine("ASMATTR " + a.AttributeType.Name + " " + string.Join(",", a.ConstructorArguments.Select(x => x.Value)));
    foreach (var t in mod.MainModule.Types.OrderBy(t => t.FullName))
        Console.WriteLine("TYPE " + t.FullName);

    foreach (var t in mod.MainModule.Types)
    {
        foreach (var a in t.CustomAttributes)
        {
            if (a.AttributeType.Name.Contains("BepInPlugin") || a.AttributeType.Name.Contains("BepInDependency"))
                Console.WriteLine("ATTR " + t.Name + " " + a.AttributeType.Name + " " + string.Join(" | ", a.ConstructorArguments.Select(x => x.Value)));
        }
        foreach (var m in t.Methods)
        {
            if (m.Body == null) continue;
            foreach (var i in m.Body.Instructions)
            {
                if (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt)
                {
                    var mr = (MethodReference)i.Operand;
                    if (mr.Name == "Create" && mr.DeclaringType.Name == "EffectList")
                        Console.WriteLine($"CALL {t.Name}.{m.Name} -> {mr.FullName} args={mr.Parameters.Count}");
                }
            }
        }
    }

    DumpMethod(mod, "MonsterLabZ", "Awake");
    Console.WriteLine("==== SPAWNS ====");
    foreach (var t in mod.MainModule.Types)
    {
        foreach (var m in t.Methods.Where(x => x.Body != null))
        {
            string last = "";
            foreach (var i in m.Body.Instructions)
            {
                if (i.Operand is string s && s is not ("assets" or "dybassets")) last = s;
                if (i.OpCode != OpCodes.Stfld) continue;
                var fr = (FieldReference)i.Operand;
                if (fr.Name != "Biome") continue;
                object? val = null;
                var prev = i.Previous;
                while (prev != null && val == null)
                {
                    if (prev.OpCode == OpCodes.Ldc_I4 || prev.OpCode == OpCodes.Ldc_I4_S) val = Convert.ToInt32(prev.Operand);
                    else if (prev.OpCode.Code >= Code.Ldc_I4_0 && prev.OpCode.Code <= Code.Ldc_I4_8) val = (int)prev.OpCode.Code - (int)Code.Ldc_I4_0;
                    else if (prev.OpCode == OpCodes.Ldc_I4_M1) val = -1;
                    prev = prev.Previous;
                }
                Console.WriteLine($"{t.Name}\t{last}\t{val}\t{BiomeName(Convert.ToInt32(val ?? 0))}");
            }
        }
    }

    string[] names = { "Spiders", "Butterfly", "ML_NaturalDisasters", "Locations", "OceanLocations", "ML_Hatchlings", "Succubus", "Molluscan", "Kraken", "DwarfGoblin", "GoblinLox", "Frigga" };
    foreach (var name in names)
    {
        var t = mod.MainModule.Types.First(x => x.Name == name);
        var m = t.Methods.First(x => x.Body != null && (x.Name == "init" || x.Name == "LocationsAwake"));
        Console.WriteLine("==== " + t.Name + "." + m.Name + " ====");
        foreach (var i in m.Body.Instructions)
        {
            if (i.Operand is string s) Console.WriteLine("  str " + s);
            if (i.OpCode == OpCodes.Stfld)
            {
                var fr = (FieldReference)i.Operand;
                if (fr.Name is "Biome" or "CanSpawn" or "Maximum" or "SpawnChance")
                    Console.WriteLine("  stfld " + fr.Name);
            }
            if (i.OpCode == OpCodes.Ldc_I4 || i.OpCode == OpCodes.Ldc_I4_S)
                Console.WriteLine("  ldc " + i.Operand);
            if (i.OpCode.Code >= Code.Ldc_I4_0 && i.OpCode.Code <= Code.Ldc_I4_8)
                Console.WriteLine("  ldc " + ((int)i.OpCode.Code - (int)Code.Ldc_I4_0));
        }
    }
    var creature = mod.MainModule.Types.First(x => x.Name == "Creature" && x.Namespace == "CreatureManager");
    foreach (var f in creature.Fields)
        Console.WriteLine("FIELD " + f.FieldType.Name + " " + f.Name);
    foreach (var m in creature.Methods)
    {
        Console.WriteLine("CREATURE METHOD " + m.Name);
        if (m.Body == null) continue;
        Console.WriteLine("--- Creature." + m.Name + " ---");
        foreach (var i in m.Body.Instructions)
        {
            if (i.Operand is string s) Console.WriteLine("  str \"" + s + "\"");
            else if (i.Operand is MethodReference mr) Console.WriteLine("  call " + mr.DeclaringType.Name + "." + mr.Name);
            else if (i.Operand is FieldReference fr) Console.WriteLine("  fld " + fr.Name);
        }
    }
}

static void DumpMethod(AssemblyDefinition mod, string type, string method)
{
    var t = mod.MainModule.Types.FirstOrDefault(x => x.Name == type);
    if (t == null) return;
    foreach (var m in t.Methods.Where(x => x.Name == method && x.Body != null))
    {
        Console.WriteLine("--- " + t.Name + "." + m.Name + " ---");
        foreach (var i in m.Body.Instructions)
        {
            if (i.Operand is string s) Console.WriteLine($"  str \"{s}\"");
            else if (i.Operand is MethodReference mr && (mr.Name.Contains("Spawn") || mr.Name.Contains("Biome") || mr.Name.Contains("CanSpawn") || mr.Name == "CanSpawn" || mr.Name.StartsWith("set_") || mr.Name.StartsWith("get_")))
                Console.WriteLine($"  {mr.DeclaringType.Name}.{mr.Name}");
        }
    }
}

static void PatchHover(AssemblyDefinition mod)
{
    var plantGrow = mod.MainModule.Types.First(t => t.Name == "ML_PlantGrow");
    if (plantGrow.Methods.All(m => m.Name != "GetHoverOffset"))
    {
        var method = new MethodDefinition(
            "GetHoverOffset",
            MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Virtual,
            mod.MainModule.TypeSystem.Single);
        var il = method.Body.GetILProcessor();
        il.Emit(OpCodes.Ldc_R4, 0f);
        il.Emit(OpCodes.Ret);
        plantGrow.Methods.Add(method);
        Console.WriteLine("Added ML_PlantGrow.GetHoverOffset() -> 0f");
    }
    else Console.WriteLine("GetHoverOffset already present");
}

static void PatchEffectList(AssemblyDefinition mod, string gamePath)
{
    var gameResolver = new DefaultAssemblyResolver();
    gameResolver.AddSearchDirectory(Path.GetDirectoryName(gamePath)!);
    var game = AssemblyDefinition.ReadAssembly(gamePath, new ReaderParameters { AssemblyResolver = gameResolver, InMemory = true });
    var native = game.MainModule.Types.First(t => t.Name == "EffectList")
        .Methods.First(m => m.Name == "Create" && m.Parameters.Count == 6);
    Console.WriteLine("Native EffectList.Create: " + native.FullName);

    var imported = mod.MainModule.ImportReference(native);
    var zdoidType = imported.Parameters[5].ParameterType;
    var noneField = game.MainModule.Types.First(t => t.Name == "ZDOID").Fields.First(f => f.Name == "None");
    var importedNone = mod.MainModule.ImportReference(noneField);

    int patched = 0;
    foreach (var t in mod.MainModule.Types)
    {
        foreach (var m in t.Methods)
        {
            if (m.Body == null) continue;
            var il = m.Body.GetILProcessor();
            var ins = m.Body.Instructions.ToList();
            foreach (var i in ins)
            {
                if (i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt) continue;
                var mr = (MethodReference)i.Operand;
                if (mr.Name != "Create" || mr.DeclaringType.Name != "EffectList") continue;
                if (mr.Parameters.Count == 6)
                {
                    i.Operand = imported;
                    Console.WriteLine($"Rebound 6-arg Create in {t.Name}.{m.Name}");
                    patched++;
                    continue;
                }
                if (mr.Parameters.Count == 5)
                {
                    il.InsertBefore(i, il.Create(OpCodes.Ldsfld, importedNone));
                    i.Operand = imported;
                    Console.WriteLine($"Patched 5-arg Create in {t.Name}.{m.Name}");
                    patched++;
                }
            }
        }
    }
    Console.WriteLine("EffectList patches: " + patched);
}

static void PatchVersion(AssemblyDefinition mod, string version)
{
    mod.Name.Version = Version.Parse(version + ".0");
    var plugin = mod.MainModule.Types.First(t => t.FullName == "MonsterLabZ.MonsterLabZ");
    var attr = plugin.CustomAttributes.First(a => a.AttributeType.Name.Contains("BepInPlugin"));
    attr.ConstructorArguments[2] = new CustomAttributeArgument(attr.ConstructorArguments[2].Type, version);
    foreach (var a in mod.MainModule.Assembly.CustomAttributes)
    {
        if (a.AttributeType.Name is "AssemblyFileVersionAttribute" or "AssemblyInformationalVersionAttribute" or "AssemblyVersionAttribute")
            a.ConstructorArguments[0] = new CustomAttributeArgument(a.ConstructorArguments[0].Type, version);
    }
    Console.WriteLine("Version " + version);
}

static string BiomeName(int flags)
{
    if (flags == 0) return "None (no natural spawn)";
    var names = new List<string>();
    if ((flags & 1) != 0) names.Add("Meadows");
    if ((flags & 2) != 0) names.Add("Swamp");
    if ((flags & 4) != 0) names.Add("Mountain");
    if ((flags & 8) != 0) names.Add("BlackForest");
    if ((flags & 16) != 0) names.Add("Plains");
    if ((flags & 32) != 0) names.Add("AshLands");
    if ((flags & 64) != 0) names.Add("DeepNorth");
    if ((flags & 256) != 0) names.Add("Ocean");
    if ((flags & 512) != 0) names.Add("Mistlands");
    return names.Count == 0 ? flags.ToString() : string.Join(", ", names);
}

static void PatchDefaultBiomes(AssemblyDefinition mod)
{
    var retarget = new Dictionary<string, int>
    {
        ["GreenSpider"] = 8, // Jumping Spider: Black Forest
        ["TreeSpider"] = 8,  // Tree Spider: Black Forest
        ["ML_LightningStorm"] = 16, // Plains only, not Meadows
    };

    int changed = 0;
    foreach (var t in mod.MainModule.Types)
    {
        foreach (var m in t.Methods.Where(x => x.Body != null))
        {
            string last = "";
            foreach (var i in m.Body.Instructions)
            {
                if (i.Operand is string s && s is not ("assets" or "dybassets")) last = s;
                if (i.OpCode != OpCodes.Stfld) continue;
                var fr = (FieldReference)i.Operand;
                if (fr.Name != "Biome") continue;
                if (!retarget.TryGetValue(last, out int biome)) continue;
                var prev = i.Previous;
                while (prev != null)
                {
                    if (prev.OpCode == OpCodes.Ldc_I4 || prev.OpCode == OpCodes.Ldc_I4_S)
                    {
                        prev.OpCode = OpCodes.Ldc_I4;
                        prev.Operand = biome;
                        Console.WriteLine($"Biome {last} -> {BiomeName(biome)}");
                        changed++;
                        break;
                    }
                    if (prev.OpCode.Code >= Code.Ldc_I4_0 && prev.OpCode.Code <= Code.Ldc_I4_8)
                    {
                        prev.OpCode = OpCodes.Ldc_I4;
                        prev.Operand = biome;
                        Console.WriteLine($"Biome {last} -> {BiomeName(biome)}");
                        changed++;
                        break;
                    }
                    prev = prev.Previous;
                }
            }
        }
    }

    var creatureCtor = mod.MainModule.Types.First(x => x.FullName == "CreatureManager.Creature")
        .Methods.First(x => x.Name == ".ctor" && x.Parameters.Count == 1);
    foreach (var i in creatureCtor.Body.Instructions)
    {
        if (i.OpCode != OpCodes.Stfld) continue;
        var fr = (FieldReference)i.Operand;
        if (fr.Name != "Biome") continue;
        var prev = i.Previous;
        while (prev != null)
        {
            if (prev.OpCode.Code >= Code.Ldc_I4_0 && prev.OpCode.Code <= Code.Ldc_I4_8)
            {
                prev.OpCode = OpCodes.Ldc_I4_0;
                prev.Operand = null;
                Console.WriteLine("Creature default Biome Meadows -> None");
                changed++;
                break;
            }
            prev = prev.Previous;
        }
    }
    Console.WriteLine("Biome patches: " + changed);
}

static void PatchSpiderCaveDistance(AssemblyDefinition mod)
{
    var awake = mod.MainModule.GetType("MonsterLabZ.Locations")?.Methods.FirstOrDefault(m => m.Name == "LocationsAwake" && m.Body != null);
    if (awake == null)
    {
        Console.WriteLine("SpiderCave distance: LocationsAwake not found");
        return;
    }

    bool inSpider = false;
    foreach (var i in awake.Body.Instructions)
    {
        if (i.Operand is string s && s == "SpiderCave01")
            inSpider = true;
        if (!inSpider) continue;
        if (i.OpCode != OpCodes.Stfld) continue;
        var fr = (FieldReference)i.Operand;
        if (fr.Name != "SpawnDistance") continue;

        Instruction? rangeCtor = i.Previous;
        while (rangeCtor != null && rangeCtor.OpCode != OpCodes.Newobj)
            rangeCtor = rangeCtor.Previous;
        if (rangeCtor?.Previous == null || rangeCtor.Previous.Previous == null)
            break;

        Instruction max = rangeCtor.Previous;
        Instruction min = max.Previous;
        if (min.OpCode == OpCodes.Ldc_R4 && max.OpCode == OpCodes.Ldc_R4)
        {
            min.Operand = 2000f;
            max.Operand = 10000f;
            Console.WriteLine("SpiderCave01 SpawnDistance -> 2000-10000");
        }
        break;
    }
}

static void PatchPerformance(AssemblyDefinition mod, string gamePath)
{
    var gameResolver = new DefaultAssemblyResolver();
    gameResolver.AddSearchDirectory(Path.GetDirectoryName(gamePath)!);
    var game = AssemblyDefinition.ReadAssembly(gamePath, new ReaderParameters { AssemblyResolver = gameResolver, InMemory = true });

    // UnityEngine.Renderer lives in UnityEngine.CoreModule, resolved through the game's managed folder.
    MethodReference? sharedMaterial = null;
    MethodReference? compareTag = null;
    foreach (var unityPath in Directory.GetFiles(Path.GetDirectoryName(gamePath)!, "UnityEngine*.dll"))
    {
        try
        {
            var ua = AssemblyDefinition.ReadAssembly(unityPath, new ReaderParameters { InMemory = true });
            var renderer = ua.MainModule.Types.FirstOrDefault(t => t.FullName == "UnityEngine.Renderer");
            var getShared = renderer?.Methods.FirstOrDefault(m => m.Name == "get_sharedMaterial" && m.Parameters.Count == 0);
            if (getShared != null)
                sharedMaterial = mod.MainModule.ImportReference(getShared);
            var component = ua.MainModule.Types.FirstOrDefault(t => t.FullName == "UnityEngine.Component");
            var ct = component?.Methods.FirstOrDefault(m => m.Name == "CompareTag" && m.Parameters.Count == 1);
            if (ct != null)
                compareTag = mod.MainModule.ImportReference(ct);
        }
        catch { }
        if (sharedMaterial != null && compareTag != null) break;
    }

    int materialFixes = 0;
    int tagFixes = 0;
    int emptyUpdates = 0;

    foreach (var t in mod.MainModule.GetTypes())
    {
        foreach (var m in t.Methods.ToList())
        {
            if (m.Body == null) continue;

            if (m.Name == "Update" && m.Parameters.Count == 0 && m.Body.CodeSize <= 2)
            {
                t.Methods.Remove(m);
                Console.WriteLine($"Removed empty {t.Name}.Update()");
                emptyUpdates++;
                continue;
            }

            var ins = m.Body.Instructions;
            for (int i = 0; i < ins.Count; i++)
            {
                var op = ins[i];
                if (op.OpCode != OpCodes.Call && op.OpCode != OpCodes.Callvirt) continue;
                var mr = (MethodReference)op.Operand;

                if (sharedMaterial != null
                    && mr.Name == "get_material"
                    && mr.DeclaringType.Name == "Renderer"
                    && mr.Parameters.Count == 0)
                {
                    op.Operand = sharedMaterial;
                    materialFixes++;
                }

                if (compareTag != null
                    && mr.Name == "op_Equality"
                    && mr.DeclaringType.Name == "String"
                    && i >= 2)
                {
                    var tagGet = ins[i - 2];
                    if ((tagGet.OpCode == OpCodes.Callvirt || tagGet.OpCode == OpCodes.Call)
                        && tagGet.Operand is MethodReference tr
                        && tr.Name == "get_tag"
                        && ins[i - 1].OpCode == OpCodes.Ldstr)
                    {
                        tagGet.OpCode = OpCodes.Nop;
                        tagGet.Operand = null;
                        op.OpCode = OpCodes.Callvirt;
                        op.Operand = compareTag;
                        tagFixes++;
                    }
                }
            }
        }
    }

    Console.WriteLine($"Perf: sharedMaterial={materialFixes} CompareTag={tagFixes} emptyUpdateRemoved={emptyUpdates}");
}

static void PatchBoatCrewLevels(AssemblyDefinition mod, string gamePath)
{
    var managed = Path.GetDirectoryName(gamePath)!;
    var gameResolver = new DefaultAssemblyResolver();
    gameResolver.AddSearchDirectory(managed);
    var game = AssemblyDefinition.ReadAssembly(gamePath, new ReaderParameters { AssemblyResolver = gameResolver, InMemory = true });
    var character = game.MainModule.GetType("Character") ?? throw new InvalidOperationException("Character not found");
    var setLevel = character.Methods.First(m => m.Name == "SetLevel" && m.Parameters.Count == 1);

    MethodDefinition? getComponent = null;
    MethodDefinition? randomRange = null;
    MethodDefinition? getName = null;
    foreach (var unityPath in Directory.GetFiles(managed, "UnityEngine*.dll"))
    {
        try
        {
            var ua = AssemblyDefinition.ReadAssembly(unityPath, new ReaderParameters { InMemory = true });
            var go = ua.MainModule.Types.FirstOrDefault(t => t.FullName == "UnityEngine.GameObject");
            var gc = go?.Methods.FirstOrDefault(m => m.Name == "GetComponent" && m.HasGenericParameters && m.Parameters.Count == 0);
            if (gc != null) getComponent = gc;
            var rnd = ua.MainModule.Types.FirstOrDefault(t => t.FullName == "UnityEngine.Random");
            var rr = rnd?.Methods.FirstOrDefault(m =>
                m.Name == "Range" && m.Parameters.Count == 2
                && m.Parameters[0].ParameterType.MetadataType == MetadataType.Int32
                && m.Parameters[1].ParameterType.MetadataType == MetadataType.Int32);
            if (rr != null) randomRange = rr;
            var obj = ua.MainModule.Types.FirstOrDefault(t => t.FullName == "UnityEngine.Object");
            var gn = obj?.Methods.FirstOrDefault(m => m.Name == "get_name" && m.Parameters.Count == 0);
            if (gn != null) getName = gn;
        }
        catch { }
        if (getComponent != null && randomRange != null && getName != null) break;
    }
    if (getComponent == null || randomRange == null || getName == null)
        throw new InvalidOperationException("Unity GetComponent/Random/get_name not found");

    var setLevelRef = mod.MainModule.ImportReference(setLevel);
    var randomRef = mod.MainModule.ImportReference(randomRange);
    var getNameRef = mod.MainModule.ImportReference(getName);
    var characterRef = mod.MainModule.ImportReference(character);
    var getCompOpen = mod.MainModule.ImportReference(getComponent);
    var getChar = new GenericInstanceMethod(getCompOpen);
    getChar.GenericArguments.Add(characterRef);

    var indexOf = mod.MainModule.ImportReference(
        typeof(string).GetMethod(nameof(string.IndexOf), new[] { typeof(string) })!);

    int patched = 0;
    foreach (var typeName in new[] { "InstantiatePrefabBoat", "InstantiatePrefabBoatKinematic" })
    {
        var type = mod.MainModule.Types.First(t => t.Name == typeName);
        var start = type.Methods.First(m => m.Name == "Start" && m.Body != null);
        if (start.Body.Instructions.Any(i => i.Operand is string s && s == "DwarfGoblin"))
        {
            Console.WriteLine(typeName + ".Start already has crew star patch");
            continue;
        }
        patched += PatchBoatStart(start, setLevelRef, randomRef, getNameRef, getChar, characterRef, indexOf);
    }
    Console.WriteLine("Boat crew star levels patched: " + patched);
}

static int PatchBoatStart(
    MethodDefinition start,
    MethodReference setLevel,
    MethodReference randomRange,
    MethodReference getName,
    MethodReference getCharacter,
    TypeReference characterType,
    MethodReference indexOf)
{
    var body = start.Body;
    var il = body.GetILProcessor();
    Instruction? stloc = null;
    for (int i = 0; i < body.Instructions.Count - 1; i++)
    {
        var op = body.Instructions[i];
        if ((op.OpCode != OpCodes.Call && op.OpCode != OpCodes.Callvirt) || op.Operand is not MethodReference mr)
            continue;
        if (!mr.Name.Contains("Instantiate")) continue;
        if (body.Instructions[i + 1].OpCode == OpCodes.Stloc_2)
        {
            stloc = body.Instructions[i + 1];
            break;
        }
    }
    if (stloc == null)
        throw new InvalidOperationException(start.DeclaringType.Name + ".Start Instantiate/stloc.2 not found");

    var after = stloc.Next ?? throw new InvalidOperationException("missing instruction after spawn");
    var charLoc = new VariableDefinition(characterType);
    var rollLoc = new VariableDefinition(start.Module.TypeSystem.Int32);
    var levelLoc = new VariableDefinition(start.Module.TypeSystem.Int32);
    body.Variables.Add(charLoc);
    body.Variables.Add(rollLoc);
    body.Variables.Add(levelLoc);

    var apply = il.Create(OpCodes.Ldloc, charLoc);
    var level1 = il.Create(OpCodes.Ldc_I4_1);
    var level2 = il.Create(OpCodes.Ldc_I4_2);

    Instruction[] inserted =
    {
        il.Create(OpCodes.Ldloc_2),
        il.Create(OpCodes.Callvirt, getName),
        il.Create(OpCodes.Ldstr, "DwarfGoblin"),
        il.Create(OpCodes.Callvirt, indexOf),
        il.Create(OpCodes.Ldc_I4_M1),
        il.Create(OpCodes.Beq, after),
        il.Create(OpCodes.Ldloc_2),
        il.Create(OpCodes.Callvirt, getCharacter),
        il.Create(OpCodes.Dup),
        il.Create(OpCodes.Stloc, charLoc),
        il.Create(OpCodes.Brfalse, after),
        il.Create(OpCodes.Ldc_I4_0),
        il.Create(OpCodes.Ldc_I4_S, (sbyte)100),
        il.Create(OpCodes.Call, randomRange),
        il.Create(OpCodes.Stloc, rollLoc),
        il.Create(OpCodes.Ldloc, rollLoc),
        il.Create(OpCodes.Ldc_I4_S, (sbyte)50),
        il.Create(OpCodes.Blt, level1),
        il.Create(OpCodes.Ldloc, rollLoc),
        il.Create(OpCodes.Ldc_I4_S, (sbyte)85),
        il.Create(OpCodes.Blt, level2),
        il.Create(OpCodes.Ldc_I4_3),
        il.Create(OpCodes.Stloc, levelLoc),
        il.Create(OpCodes.Br, apply),
        level1,
        il.Create(OpCodes.Stloc, levelLoc),
        il.Create(OpCodes.Br, apply),
        level2,
        il.Create(OpCodes.Stloc, levelLoc),
        apply,
        il.Create(OpCodes.Ldloc, levelLoc),
        il.Create(OpCodes.Callvirt, setLevel),
    };

    foreach (var i in inserted)
        il.InsertBefore(after, i);

    if (body.MaxStackSize < 4)
        body.MaxStackSize = 4;
    return 1;
}


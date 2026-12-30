using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

#if INSTRUMENT
using Mono.Cecil;
using Mono.Cecil.Cil;

// Only rewrite the disposable test executable. No instrumentation in the player.
internal static class Instrument
{
    private static readonly string[] Targets = { "Duel", "BotPilot", "BotRoute", "LanRoom", "LanWire", "ProfileStats" };

    private static void Main(string[] args)
    {
        using (var assembly = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { InMemory = true }))
        {
            var module = assembly.MainModule;
            var hit = module.Types.Single(t => t.Name == "Coverage").Methods.Single(m => m.Name == "Hit");
            var methods = new List<string>();
            foreach (var type in module.Types.Where(t => Targets.Contains(t.Name)))
            foreach (var method in type.Methods.Where(m => m.HasBody && !m.IsConstructor && !m.Name.StartsWith("<")))
            {
                var il = method.Body.GetILProcessor();
                var first = method.Body.Instructions[0];
                il.InsertBefore(first, il.Create(OpCodes.Ldstr, method.FullName));
                il.InsertBefore(first, il.Create(OpCodes.Call, hit));
                methods.Add(method.FullName);
            }
            if (methods.Count == 0) throw new InvalidOperationException("No coverage targets");
            File.WriteAllLines(args[1], methods);
            assembly.Write(args[0]);
        }
    }
}
#else
internal static class Coverage
{
    private static readonly HashSet<string> Hits = new HashSet<string>();
    static Coverage()
    {
        AppDomain.CurrentDomain.ProcessExit += (_, __) =>
        {
            lock (Hits) File.WriteAllLines(typeof(Coverage).Assembly.Location + ".hits", Hits);
        };
    }

    public static void Hit(string method)
    {
        lock (Hits) Hits.Add(method);
    }
}
#endif

using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Instrument a disposable copy only. Each conditional jump has two outgoing edges.
// An inline probe preserves the evaluation stack and records each edge once.
internal static class BranchProbe
{
    private static void Main(string[] args)
    {
        string input = args[0], output = args[1], report = Path.GetFullPath(args[2]);
        if (File.Exists(output) || File.Exists(report) || File.Exists(report + ".edges"))
            throw new IOException("New probe paths required");
        using (var assembly = AssemblyDefinition.ReadAssembly(input))
        {
            var module = assembly.MainModule;
            var target = module.Types.Single(t => t.Name == args[3]);
            var method = target.Methods.Single(m => m.Name == args[4]);
            var body = method.Body;
            var il = body.GetILProcessor();
            var append = module.ImportReference(typeof(File).GetMethod("AppendAllText", new[] { typeof(string), typeof(string) }));
            var original = body.Instructions.ToArray();
            foreach (var instruction in original)
            {
                if (instruction.OpCode.OperandType != OperandType.ShortInlineBrTarget) continue;
                // Widen short jumps before inserting blocks so the offsets cannot overflow.
                string name = instruction.OpCode.Code.ToString();
                instruction.OpCode = (OpCode)typeof(OpCodes).GetField(name.Substring(0, name.Length - 2)).GetValue(null);
            }
            int count = 0;
            foreach (var jump in original.Where(i => i.OpCode.FlowControl == FlowControl.Cond_Branch))
            {
                if (!(jump.Operand is Instruction destination))
                    throw new NotSupportedException("Switch needs a multi-way probe");
                var next = jump.Next;
                Instruction Edge(string direction, Instruction resume)
                {
                    string label = target.Name + "." + method.Name + " IL_" + jump.Offset.ToString("X4") + " " + jump.OpCode + " " + direction;
                    File.AppendAllText(report + ".edges", label + "\n");
                    var seen = new FieldDefinition("Probe" + count++, FieldAttributes.Private | FieldAttributes.Static, module.TypeSystem.Boolean);
                    target.Fields.Add(seen);
                    var start = il.Create(OpCodes.Ldsfld, seen);
                    il.InsertBefore(next, start);
                    il.InsertBefore(next, il.Create(OpCodes.Brtrue, resume));
                    il.InsertBefore(next, il.Create(OpCodes.Ldc_I4_1));
                    il.InsertBefore(next, il.Create(OpCodes.Stsfld, seen));
                    il.InsertBefore(next, il.Create(OpCodes.Ldstr, report));
                    il.InsertBefore(next, il.Create(OpCodes.Ldstr, label + "\n"));
                    il.InsertBefore(next, il.Create(OpCodes.Call, append));
                    il.InsertBefore(next, il.Create(OpCodes.Br, resume));
                    return start;
                }
                Edge("fallthrough", next);
                jump.Operand = Edge("jump", destination);
            }
            if (count == 0) throw new InvalidOperationException("No conditional branches");
            assembly.Write(output);
        }
    }
}

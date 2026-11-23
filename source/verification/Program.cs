using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

const string stockHash = "D35BBA8DC6B6F2579FAD9ECAE076ACA644AFDB68C4374C4D655938192EA912AF";
const string hookType = "Deadfire.DialogOverhaul.Hooks";
const string manager = "Game.UI.UIConversationManager";
try
{
    Verify(args);
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine("Assembly verification failed: " + error.Message);
    return 1;
}

static void Verify(string[] args)
{
    var tails = new Dictionary<string, string>
    {
        [$"System.Void {manager}::Show()"] = "Begin",
        [$"System.Void {manager}::CheckRebuildContent()"] = "Capture",
        [$"System.Void {manager}::OnWillAdvanceToPlayerResponse(System.String)"] = "Reply",
        [$"System.Void {manager}::OnWillContinue()"] = "Advance",
        [$"System.Boolean {manager}::Hide(System.Boolean)"] = "End",
        ["System.Void Game.UI.UIOptionsManager::Show()"] = "Options"
    };

    if (args.Length is < 2 or > 3) throw new ArgumentException("Expected original DLL, patched DLL and optional game Managed directory.");
    using var input = File.OpenRead(args[0]);
    Require(Convert.ToHexString(SHA256.HashData(input)) == stockHash, "The backup does not match the supported stock DLL.");
    using var resolver = new DefaultAssemblyResolver();
    if (args.Length == 3) resolver.AddSearchDirectory(args[2]);
    using var original = AssemblyDefinition.ReadAssembly(args[0]);
    using var patched = AssemblyDefinition.ReadAssembly(args[1], new ReaderParameters { AssemblyResolver = resolver });
    var mod = patched.MainModule;
    Require(original.Name.FullName == patched.Name.FullName && original.MainModule.RuntimeVersion == mod.RuntimeVersion,
        "Assembly identity or CLR version changed.");
    if (OperatingSystem.IsWindows())
    {
        var stockVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(args[0]);
        var releaseVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(args[1]);
        Require(stockVersion.FileVersion == releaseVersion.FileVersion && stockVersion.ProductVersion == releaseVersion.ProductVersion &&
            stockVersion.CompanyName == releaseVersion.CompanyName && stockVersion.OriginalFilename == releaseVersion.OriginalFilename,
            "The game's Windows file version information changed.");
    }
    var stockReferences = original.MainModule.AssemblyReferences.Select(r => r.FullName).ToHashSet();
    foreach (var reference in mod.AssemblyReferences)
    {
        if (!stockReferences.Remove(reference.FullName))
            Require(reference.Name.StartsWith("UnityEngine.") && reference.Version == new Version(0, 0, 0, 0),
                "Unexpected assembly dependency: " + reference.FullName);
    }
    Require(stockReferences.Count == 0, "Stock assembly references were removed or changed.");
    Require(mod.GetType(hookType) != null && mod.GetType("Deadfire.DialogOverhaul.DialogueView") != null,
        "The embedded dialogue types are missing.");

    var stockTypes = original.MainModule.GetTypes().ToArray();
    var writtenTypes = mod.GetTypes().Take(stockTypes.Length).ToArray();
    Require(writtenTypes.Length == stockTypes.Length, "Stock game types are missing.");
    Require(original.MainModule.Resources.Count == mod.Resources.Count, "The game resource count changed.");
    int unchanged = 0, hooked = 0, fields = 0;
    foreach (var (type, writtenType) in stockTypes.Zip(writtenTypes))
    {
        Require(type.FullName == writtenType.FullName && type.Attributes == writtenType.Attributes &&
            type.BaseType?.FullName == writtenType.BaseType?.FullName, "Stock type changed: " + type.FullName);
        Require(type.Methods.Count == writtenType.Methods.Count && type.Fields.Count == writtenType.Fields.Count,
            "Stock member count changed: " + type.FullName);
        foreach (var (field, writtenField) in type.Fields.Zip(writtenType.Fields))
        {
            Require(field.FullName == writtenField.FullName && field.Attributes == writtenField.Attributes &&
                Equals(field.Constant, writtenField.Constant) && field.InitialValue.SequenceEqual(writtenField.InitialValue),
                "Stock field changed: " + field.FullName);
            fields++;
        }
        foreach (var (method, written) in type.Methods.Zip(writtenType.Methods))
        {
            Require(method.FullName == written.FullName && method.Attributes == written.Attributes &&
                method.ImplAttributes == written.ImplAttributes && method.HasBody == written.HasBody, method.FullName);
            if (!method.HasBody) continue;
            tails.TryGetValue(method.FullName, out string? tail);
            VerifyBody(method, written, tail);
            if (tail == null) unchanged++; else hooked++;
        }
    }
    Require(hooked == tails.Count, "Did not find all six game methods.");

    if (args.Length == 3)
    {
        // Resolve against the shipped Unity/Mono APIs. In particular the current game
        // splits UnityEngine across modules, and internal references must bind locally.
        var seen = new HashSet<string>();
        foreach (var type in mod.GetTypes().Where(t => t.FullName.StartsWith("Deadfire.DialogOverhaul.", StringComparison.Ordinal)))
        {
            foreach (var body in type.Methods.Where(m => m.HasBody).Select(m => m.Body))
            foreach (var member in body.Instructions.Select(i => i.Operand).OfType<MemberReference>())
            {
                if (!seen.Add(member.FullName) || member is GenericParameter) continue;
                if (member is TypeSpecification spec && spec.GetElementType() is GenericParameter) continue;
                Require(member.Resolve() != null, "Unresolvable dialogue member: " + member.FullName);
            }
        }
        Console.WriteLine($"Resolved the embedded dialogue IL's member references against the game ({seen.Count} distinct operands).");
    }
    Console.WriteLine($"Verified the stock SHA-256, embedded dialogue, both camera sites, all six game hooks, {fields:N0} stock fields and {unchanged:N0} unchanged game method bodies.");
}

static void Require(bool condition, string problem)
{
    if (!condition) throw new InvalidDataException(problem);
}

// Walk the stock IL and the release IL in lockstep. Map each stock instruction's
// branch target to the first instruction in its replacement (including return
// hooks). This also checks switch targets and exception-handler boundaries.
static void VerifyBody(MethodDefinition stock, MethodDefinition patched, string? tail)
{
    var before = stock.Body;
    var after = patched.Body;
    void Check(bool ok) => Require(ok, "Unexpected IL in " + stock.FullName);
    Check(before.InitLocals == after.InitLocals && before.Variables.Select(v => v.VariableType.FullName)
        .SequenceEqual(after.Variables.Select(v => v.VariableType.FullName)));
    Check(before.ExceptionHandlers.Count == after.ExceptionHandlers.Count);
    var targets = new Dictionary<Instruction, Instruction>(before.Instructions.Count);
    var branches = new List<(Instruction Source, Instruction Destination)>();
    int index = 0, returns = 0, cameras = 0;
    Instruction Next()
    {
        Check(index < after.Instructions.Count);
        return after.Instructions[index++];
    }
    void Arg0() => Check(Next().OpCode == OpCodes.Ldarg_0);
    void Hook(string name)
    {
        var call = Next();
        Check(call.OpCode == OpCodes.Call && call.Operand is MethodReference method &&
            method.DeclaringType.FullName == hookType && method.Name == name &&
            method.Resolve()?.Module == patched.Module);
    }
    if (tail == "Capture") { Arg0(); Hook("BeforeCapture"); }
    foreach (var old in before.Instructions)
    {
        Check(index < after.Instructions.Count);
        targets.Add(old, after.Instructions[index]);
        if (tail != null && old.OpCode == OpCodes.Ret)
        {
            Arg0();
            if (tail == "Reply") Check(Next().OpCode == OpCodes.Ldarg_1);
            Hook(tail);
            returns++;
        }
        var current = Next();
        string Opcode(Instruction ins) => ins.OpCode.OperandType == OperandType.ShortInlineBrTarget
            ? ins.OpCode.Name[..^2] : ins.OpCode.Name;
        Check(Opcode(old) == Opcode(current));
        switch (old.Operand)
        {
            case Instruction branch:
                branches.Add((branch, (Instruction)current.Operand));
                break;
            case Instruction[] cases:
                var destinations = (Instruction[])current.Operand;
                Check(cases.Length == destinations.Length);
                branches.AddRange(cases.Zip(destinations));
                break;
            default:
                Check(Equals(Operand(old.Operand), Operand(current.Operand)));
                break;
        }
        if (tail == "Capture" && old.Operand is MethodReference getter &&
            getter.DeclaringType.FullName == "Game.CameraControl" && getter.Name == "get_DefaultSpeakerCameraOffset")
        {
            Arg0(); Hook("CameraOffset"); cameras++;
        }
    }
    Check(index == after.Instructions.Count && (tail == null || returns > 0) && (tail != "Capture" || cameras == 2));
    foreach (var pair in branches) Check(targets[pair.Source] == pair.Destination);
    Instruction? Target(Instruction? ins) => ins == null ? null : targets[ins];
    foreach (var (a, b) in before.ExceptionHandlers.Zip(after.ExceptionHandlers))
        Check(a.HandlerType == b.HandlerType && a.CatchType?.FullName == b.CatchType?.FullName &&
            Target(a.TryStart) == b.TryStart && Target(a.TryEnd) == b.TryEnd &&
            Target(a.HandlerStart) == b.HandlerStart && Target(a.HandlerEnd) == b.HandlerEnd &&
            Target(a.FilterStart) == b.FilterStart);
}

static object? Operand(object? operand) => operand switch
{
    MemberReference m => m.FullName,
    VariableDefinition v => v.Index,
    ParameterDefinition p => p.Index,
    CallSite site => site.FullName,
    _ => operand
};

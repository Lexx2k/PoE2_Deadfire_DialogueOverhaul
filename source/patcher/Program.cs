using AsmResolver.DotNet;
using AsmResolver.DotNet.Builder;
using AsmResolver.DotNet.Cloning;
using AsmResolver.PE.DotNet.Cil;

try
{
    if (args.Length != 3)
        throw new ArgumentException("Usage: Patcher original.dll interface.dll output.dll");

    var game = ModuleDefinition.FromFile(args[0]);
    var ui = ModuleDefinition.FromFile(args[1]);
    var cloner = new MemberCloner(game);
    foreach (var type in ui.TopLevelTypes.Where(t => !t.IsModuleType))
    {
        // Roslyn emits a private data container in both assemblies.
        if (type.Name == "<PrivateImplementationDetails>")
            type.Namespace = "Deadfire.DialogOverhaul";
        if (game.TopLevelTypes.Any(t => t.FullName == type.FullName))
            throw new InvalidDataException("Duplicate type: " + type.FullName);
        cloner.Include(type);
    }
    foreach (var type in cloner.Clone().ClonedTopLevelTypes)
        game.TopLevelTypes.Add(type);

    var hooks = game.TopLevelTypes.Single(t => t.FullName == "Deadfire.DialogOverhaul.Hooks");
    var conversation = game.TopLevelTypes.Single(t => t.FullName == "Game.UI.UIConversationManager");
    var options = game.TopLevelTypes.Single(t => t.FullName == "Game.UI.UIOptionsManager");
    MethodDefinition Hook(string name) => hooks.Methods.Single(m => m.Name == name);
    AddReturnHook(Target(conversation, "Show"), Hook("Begin"));
    var rebuild = Target(conversation, "CheckRebuildContent");
    AddReturnHook(rebuild, Hook("Capture"));
    AddReturnHook(Target(conversation, "OnWillAdvanceToPlayerResponse", "System.String"), Hook("Reply"), passReply: true);
    AddReturnHook(Target(conversation, "OnWillContinue"), Hook("Advance"));
    // End returns the existing Boolean result to the caller.
    AddReturnHook(Target(conversation, "Hide", "System.Boolean"), Hook("End"));
    AddReturnHook(Target(options, "Show"), Hook("Options"));

    var body = rebuild.CilMethodBody!.Instructions;
    body.Insert(0, new CilInstruction(CilOpCodes.Ldarg_0));
    body.Insert(1, new CilInstruction(CilOpCodes.Call, Hook("BeforeCapture")));
    var cameraSites = body.Where(i =>
        i.OpCode.Code is CilCode.Call or CilCode.Callvirt &&
        i.Operand is IMethodDescriptor m && m.DeclaringType?.FullName == "Game.CameraControl" &&
        m.Name == "get_DefaultSpeakerCameraOffset").ToArray();
    if (cameraSites.Length != 2)
        throw new InvalidDataException("Expected two conversation camera offset requests.");
    foreach (var site in cameraSites)
    {
        int index = body.IndexOf(site);
        body.Insert(index + 1, new CilInstruction(CilOpCodes.Ldarg_0));
        body.Insert(index + 2, new CilInstruction(CilOpCodes.Call, Hook("CameraOffset")));
    }

    game.Write(args[2], new ManagedPEImageBuilder(MetadataBuilderFlags.PreserveAll));
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}

static MethodDefinition Target(TypeDefinition type, string name, params string[] parameters)
{
    var method = type.Methods.Single(m => m.Name == name && !m.IsStatic &&
        m.Signature!.ParameterTypes.Select(p => p.FullName).SequenceEqual(parameters));
    if (method.Signature!.ReturnType.FullName != (name == "Hide" ? "System.Boolean" : "System.Void"))
        throw new InvalidDataException("Unexpected result type: " + method.FullName);
    return method;
}

static void AddReturnHook(MethodDefinition method, MethodDefinition hook, bool passReply = false)
{
    var body = method.CilMethodBody!;
    var instructions = body.Instructions;
    var ret = instructions.Single(i => i.OpCode.Code == CilCode.Ret);
    // Existing branches to the return must also execute the new hook.
    ret.ReplaceWith(CilOpCodes.Ldarg_0);
    int next = instructions.IndexOf(ret) + 1;
    if (passReply)
        instructions.Insert(next++, new CilInstruction(CilOpCodes.Ldarg_1));
    instructions.Insert(next++, new CilInstruction(CilOpCodes.Call, hook));
    instructions.Insert(next, new CilInstruction(CilOpCodes.Ret));

    // Short branches may gain distance when a hook is added between endpoints.
    foreach (var instruction in instructions.Where(i => i.OpCode.OperandType == CilOperandType.ShortInlineBrTarget))
    {
        var longForm = instruction.OpCode.Code == CilCode.Leave_S
            ? CilOpCodes.Leave
            : CilOpCodes.SingleByteOpCodes[(int)instruction.OpCode.Code + (int)CilCode.Br - (int)CilCode.Br_S];
        instruction.OpCode = longForm;
    }
    body.ComputeMaxStackOnBuild = true;
}

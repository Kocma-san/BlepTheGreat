using Mono.Cecil;
using Mono.Cecil.Cil;
using Serilog;
using IDONTNEEDTHIS = System.Reflection;

namespace Blep.Core;

public static class Patcher
{
    private static readonly ILogger _logger = Log.ForContext(typeof(Patcher));

    public static void UnPatch(string path)
    {
        string dllPath = Path.Combine(path, "VintagestoryLib.dll");
        string dllOrigPath = $"{dllPath}.orig";
        string dllTempPath = $"{dllPath}.tmp";

        if (!File.Exists(dllOrigPath))
        {
            _logger.Warning("File {1} not found. Probably game not patched yet!", dllOrigPath);
            return;
        }      

        if (File.Exists(dllTempPath))
        {
            File.Delete(dllTempPath);
        }

        File.Replace(dllOrigPath, dllPath, null);
        _logger.Information("Succesfully unpatched game!");
    }

    public static void PatchAll(string path, string playerName, string playerUID)
    {
        string dllPath = Path.Combine(path, "VintagestoryLib.dll");

        if (!File.Exists(dllPath))
        {
            _logger.Warning("File {1} not found", dllPath);
            return;
        }

        string dllTempPath = $"{dllPath}.tmp";
        string dllOrigPath = $"{dllPath}.orig";

        _logger.Debug("Start patching {dllPath}", dllPath);

        try
        {
            if (!File.Exists(dllOrigPath))
            {
                _logger.Debug("Game backed up as {0}", dllOrigPath);
                File.Copy(dllPath, dllOrigPath);
            }

            using var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(path);
            resolver.AddSearchDirectory(AppContext.BaseDirectory);            

            using (var assembly = AssemblyDefinition.ReadAssembly(dllOrigPath, new ReaderParameters { ReadWrite = false, InMemory = true, AssemblyResolver = resolver }))
            {
                var module = assembly.MainModule;

                var typeClientSettings = GetTypeDefinition(module, "Vintagestory.Client.NoObf.ClientSettings");
                var typeSessionManager = GetTypeDefinition(module, "Vintagestory.Client.MaxObf.SessionManager");

                PatchIsCachedSessionKeyValid(module, typeSessionManager, typeClientSettings);
                PatchDoLogin(module, typeSessionManager, typeClientSettings, playerName, playerUID);
                PatchDoLogout(module, typeSessionManager, typeClientSettings);
                PatchRequestMpToken(module, typeSessionManager, typeClientSettings);
                PatchValidateSessionKeyWithServer(module, typeSessionManager, typeClientSettings);

                assembly.Write(dllTempPath);
            }

            File.Replace(dllTempPath, dllPath, null);

            _logger.Debug("Succesfully patched vintagerstorylib.dll");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error during game pathing:");
            if (File.Exists(dllTempPath))
            {
                File.Delete(dllTempPath);
            }
        }
    }

    private static TypeDefinition GetTypeDefinition(ModuleDefinition module, string typeName)
    {
        var type = module.GetType(typeName);

        if (type is null)
            throw new Exception($"Class {typeName} not found.");

        return type;
    }

    private static MethodDefinition GetMethodDefinition(TypeDefinition type, string methodName)
    {
        //_logger.Debug("Len {0} | {1} | {2}", type.Name, type.Methods.Count, methodName);
        var methods = type.Methods.Where(method => method.Name == methodName);

        if (!methods.Any())
            throw new Exception($"Method {type.FullName}.{methodName} is missing");
        if (methods.Count() > 1)
            throw new Exception($"Method {type.FullName}.{methodName} has multiple overloads");

        return methods.First();
    }

    private static PropertyDefinition GetPropertyDefinition(TypeDefinition type, string propertyName)
    {
        var properties = type.Properties.Where(property => property.Name == propertyName);

        if (!properties.Any())
            throw new Exception($"Property {type.FullName}.{propertyName} is missing"); ;
        if (properties.Count() > 1)
            throw new Exception($"Property {type.FullName}.{propertyName} has multiple overloads");

        return properties.First();
    }

    private static ILProcessor GetILProcessorForMethod(TypeDefinition type, MethodDefinition method)
    {
        method.Body = new MethodBody(method)
        {
            InitLocals = false,
            MaxStackSize = 1,
        };
        return method.Body.GetILProcessor();
    }

    private static ParameterDefinition GetParameterByName(MethodDefinition method, string parameterName)
    {
        var parameter = method.Parameters.Single(para => para.Name == parameterName);

        if (parameter is null)
            throw new Exception($"Parameter {parameterName} not found.");

        return parameter;
    }

    private static void PatchDoLogout(ModuleDefinition module, TypeDefinition typeSessionManager, TypeDefinition typeClientSettings)
    {
        var method = GetMethodDefinition(typeSessionManager, "DoLogout");

        var il = GetILProcessorForMethod(typeSessionManager, method);

        var property = GetPropertyDefinition(typeClientSettings, "UserEmail");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "MpToken");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "Sessionkey");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "SessionSignature");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "PlayerUID");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "PlayerName");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Call, property.SetMethod);

        il.Emit(OpCodes.Ret);
    }

    private static void PatchIsCachedSessionKeyValid(ModuleDefinition module, TypeDefinition typeSessionManager, TypeDefinition typeClientSettings)
    {
        var method = GetMethodDefinition(typeSessionManager, "IsCachedSessionKeyValid");

        var il = GetILProcessorForMethod(typeSessionManager, method);

        var isNullOrEmptyMethod = new MethodReference("IsNullOrEmpty", module.TypeSystem.Boolean, module.TypeSystem.String);
        isNullOrEmptyMethod.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));

        var getSessionkey = GetPropertyDefinition(typeClientSettings, "Sessionkey").GetMethod;
        var getPlayerUID = GetPropertyDefinition(typeClientSettings, "PlayerUID").GetMethod;

        var returnFalse = Instruction.Create(OpCodes.Ldc_I4_0);

        // ClientSettings.Sessionkey == null ---> return false
        il.Emit(OpCodes.Call, getSessionkey);
        il.Emit(OpCodes.Brfalse, returnFalse);

        // string.IsNullOrEmpty(ClientSettings.PlayerUID) ---> return false
        il.Emit(OpCodes.Call, getPlayerUID);
        il.Emit(OpCodes.Call, isNullOrEmptyMethod);
        il.Emit(OpCodes.Brtrue, returnFalse);

        // return true;
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Ret);

        // return false;
        il.Append(returnFalse);
        il.Emit(OpCodes.Ret);
    }

    private static void PatchDoLogin(ModuleDefinition module, TypeDefinition typeSessionManager, TypeDefinition typeClientSettings, string playerName, string playerUID)
    {
        var method = GetMethodDefinition(typeSessionManager, "DoLogin");

        var il = GetILProcessorForMethod(typeSessionManager, method);

        var property = GetPropertyDefinition(typeClientSettings, "UserEmail");
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "MpToken");
        il.Emit(OpCodes.Ldstr, "0");
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "Sessionkey");
        il.Emit(OpCodes.Ldstr, "0");
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "SessionSignature");
        il.Emit(OpCodes.Ldstr, "0");
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "PlayerUID");
        il.Emit(OpCodes.Ldstr, playerUID);
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "PlayerName");
        il.Emit(OpCodes.Ldstr, playerName);
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "HasGameServer");
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Call, property.SetMethod);

        property = GetPropertyDefinition(typeClientSettings, "Entitlements");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Call, property.SetMethod);

        var afterIf = Instruction.Create(OpCodes.Nop);

        var methodIsCachedSessionKeyValid = GetMethodDefinition(typeSessionManager, "IsCachedSessionKeyValid");
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Callvirt, methodIsCachedSessionKeyValid);
        il.Emit(OpCodes.Brfalse_S, afterIf);

        var actionOnLoginComplete = GetParameterByName(method, "OnLoginComplete");
        if (actionOnLoginComplete.ParameterType is not GenericInstanceType actionType || actionType.GetElementType().FullName != "System.Action`4")
            throw new Exception($"Unexpected type. Got: {actionOnLoginComplete.ParameterType.FullName}");

        var actionInvoke = new MethodReference("Invoke", module.TypeSystem.Void, actionType) { HasThis = true };
        foreach (var arg in actionType.ElementType.GenericParameters)
        {
            actionInvoke.Parameters.Add(new ParameterDefinition(arg));
        }

        // OnLoginComplete(EnumAuthServerResponse.Good, "allGood", string.Empty, string.Empty);
        il.Emit(OpCodes.Ldarg, actionOnLoginComplete);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ldstr, "allGood");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Callvirt, actionInvoke);
        il.Emit(OpCodes.Ret);

        il.Append(afterIf);
        // OnLoginComplete(EnumAuthServerResponse.Bad, "invalidcachedsessionkey", string.Empty, string.Empty);
        il.Emit(OpCodes.Ldarg, actionOnLoginComplete);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Ldstr, "invalidcachedsessionkey");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Callvirt, actionInvoke);
        il.Emit(OpCodes.Ret);
    }

    private static void PatchRequestMpToken(ModuleDefinition module, TypeDefinition typeSessionManager, TypeDefinition typeClientSettings)
    {
        var method = GetMethodDefinition(typeSessionManager, "RequestMpToken");

        var il = GetILProcessorForMethod(typeSessionManager, method);

        var actionOnValidationComplete = GetParameterByName(method, "OnValidationComplete");
        if (actionOnValidationComplete.ParameterType is not GenericInstanceType actionType)
            throw new Exception($"Unexpected type. Got: {actionOnValidationComplete.ParameterType.FullName}");

        var actionInvoke = new MethodReference("Invoke", module.TypeSystem.Void, actionType) { HasThis = true };
        foreach (var arg in actionType.ElementType.GenericParameters)
        {
            actionInvoke.Parameters.Add(new ParameterDefinition(arg));
        }

        // OnValidationComplete(EnumAuthServerResponse.Good, "");
        il.Emit(OpCodes.Ldarg, actionOnValidationComplete);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ldstr, "");
        il.Emit(OpCodes.Callvirt, actionInvoke);
        il.Emit(OpCodes.Ret);
    }

    private static void PatchValidateSessionKeyWithServer(ModuleDefinition module, TypeDefinition typeSessionManager, TypeDefinition typeClientSettings)
    {
        var method = GetMethodDefinition(typeSessionManager, "ValidateSessionKeyWithServer");

        var il = GetILProcessorForMethod(typeSessionManager, method);

        var actionOnValidationComplete = GetParameterByName(method, "OnValidationComplete");
        if (actionOnValidationComplete.ParameterType is not GenericInstanceType actionType)
            throw new Exception($"Unexpected type. Got: {actionOnValidationComplete.ParameterType.FullName}");

        var actionInvoke = new MethodReference("Invoke", module.TypeSystem.Void, actionType) { HasThis = true };
        foreach (var arg in actionType.ElementType.GenericParameters)
        {
            actionInvoke.Parameters.Add(new ParameterDefinition(arg));
        }

        // OnValidationComplete(EnumAuthServerResponse.Good);
        il.Emit(OpCodes.Ldarg, actionOnValidationComplete);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Callvirt, actionInvoke);
        il.Emit(OpCodes.Ret);
    }
}
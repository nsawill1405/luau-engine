using System.Text;

namespace LuauEngine.Scripting;

public sealed partial class LuauRuntime
{
    public LuauModule LoadModule(string chunkName, string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chunkName);
        ArgumentNullException.ThrowIfNull(source);

        lock (sync)
        {
            ThrowIfDisposed();
            ThrowIfNotSealed();
            byte[] errorBuffer = CreateErrorBuffer();
            byte[] sourceBytes = NullTerminatedUtf8(source);
            int status = NativeMethods.luau_bridge_load_module(
                vm,
                chunkName,
                sourceBytes,
                out int moduleReference,
                errorBuffer,
                errorBuffer.Length);
            if (status == 0)
            {
                throw new LuauScriptException(ReadError(errorBuffer));
            }

            var module = new LuauModule(this, moduleReference);
            handles.Add(module);
            return module;
        }
    }

    public LuauInstance CreateInstance(LuauModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (!module.IsOwnedBy(this))
        {
            throw new ArgumentException("The Luau module belongs to a different runtime.", nameof(module));
        }

        lock (sync)
        {
            ThrowIfDisposed();
            int status = NativeMethods.luau_bridge_create_instance(vm, module.Reference, out int instanceReference);
            if (status == 0)
            {
                throw new LuauScriptException("Could not create the Luau instance.");
            }

            var instance = new LuauInstance(this, instanceReference);
            handles.Add(instance);
            return instance;
        }
    }

    public void SetNumber(LuauInstance instance, string key, double value)
    {
        SetInstanceValue(
            instance,
            key,
            () => NativeMethods.luau_bridge_instance_set_number(vm, instance.Reference, key, value));
    }

    public void SetBoolean(LuauInstance instance, string key, bool value)
    {
        SetInstanceValue(
            instance,
            key,
            () => NativeMethods.luau_bridge_instance_set_boolean(vm, instance.Reference, key, value ? 1 : 0));
    }

    public void SetString(LuauInstance instance, string key, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        SetInstanceValue(
            instance,
            key,
            () => NativeMethods.luau_bridge_instance_set_string(vm, instance.Reference, key, bytes, bytes.Length));
    }

    public void SetVector(LuauInstance instance, string key, System.Numerics.Vector3 value)
    {
        SetInstanceValue(
            instance,
            key,
            () => NativeMethods.luau_bridge_instance_set_vector(
                vm,
                instance.Reference,
                key,
                value.X,
                value.Y,
                value.Z));
    }

    private const int FieldStringBufferLength = 1088;

    // reads one field off the instance table; unknown keys come back as Nil. strings longer than
    // the buffer are truncated, which the sync layer never sees because it caps at 1 KB
    public LuauInstanceField GetInstanceField(LuauInstance instance, string key)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!instance.IsOwnedBy(this))
        {
            throw new ArgumentException("The Luau instance belongs to a different runtime.", nameof(instance));
        }

        lock (sync)
        {
            ThrowIfDisposed();
            byte[] stringBuffer = new byte[FieldStringBufferLength];
            float[] vector = new float[3];
            int status = NativeMethods.luau_bridge_instance_get_field(
                vm,
                instance.Reference,
                key,
                out int type,
                out double number,
                vector,
                stringBuffer,
                stringBuffer.Length,
                out int stringLength);
            if (status == 0)
            {
                throw new LuauScriptException("Could not read the Luau instance field '" + key + "'.");
            }

            var luauType = (LuauType)type;
            return luauType switch
            {
                LuauType.Boolean => new LuauInstanceField(luauType, 0.0, number != 0.0, null, default),
                LuauType.Number => new LuauInstanceField(luauType, number, false, null, default),
                LuauType.String => new LuauInstanceField(
                    luauType,
                    0.0,
                    false,
                    Encoding.UTF8.GetString(stringBuffer, 0, Math.Min(stringLength, stringBuffer.Length - 1)),
                    default),
                LuauType.Vector => new LuauInstanceField(
                    luauType, 0.0, false, null, new System.Numerics.Vector3(vector[0], vector[1], vector[2])),
                _ => new LuauInstanceField(luauType, 0.0, false, null, default),
            };
        }
    }

    public bool CallMethod(LuauInstance instance, string methodName, double? argument = null)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentException.ThrowIfNullOrWhiteSpace(methodName);
        if (!instance.IsOwnedBy(this))
        {
            throw new ArgumentException("The Luau instance belongs to a different runtime.", nameof(instance));
        }

        lock (sync)
        {
            ThrowIfDisposed();
            byte[] errorBuffer = CreateErrorBuffer();
            int status = NativeMethods.luau_bridge_call_method(
                vm,
                instance.Reference,
                methodName,
                argument.HasValue ? 1 : 0,
                argument ?? 0.0,
                out int called,
                errorBuffer,
                errorBuffer.Length);
            if (status == 0)
            {
                throw new LuauScriptException(ReadError(errorBuffer));
            }

            return called != 0;
        }
    }

    private void SetInstanceValue(LuauInstance instance, string key, Func<int> setValue)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!instance.IsOwnedBy(this))
        {
            throw new ArgumentException("The Luau instance belongs to a different runtime.", nameof(instance));
        }

        lock (sync)
        {
            ThrowIfDisposed();
            if (setValue() == 0)
            {
                throw new LuauScriptException("Could not set the Luau instance field.");
            }
        }
    }

}

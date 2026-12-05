using System.Numerics;
using System.Text;

namespace LuauEngine.Scripting;

public sealed class LuauCall
{
    private readonly IntPtr handle;
    private readonly string functionName;

    internal LuauCall(IntPtr handle, string functionName)
    {
        this.handle = handle;
        this.functionName = functionName;
    }

    public int ArgCount => LuauRuntime.NativeMethods.luau_bridge_call_arg_count(handle);

    public LuauType GetType(int index)
    {
        ValidateIndex(index);
        return (LuauType)LuauRuntime.NativeMethods.luau_bridge_call_arg_type(handle, index);
    }

    public double GetNumber(int index)
    {
        RequireType(index, LuauType.Number, "a number");
        return LuauRuntime.NativeMethods.luau_bridge_call_arg_number(handle, index);
    }

    public bool GetBoolean(int index)
    {
        RequireType(index, LuauType.Boolean, "a boolean");
        return LuauRuntime.NativeMethods.luau_bridge_call_arg_boolean(handle, index) != 0;
    }

    public string GetString(int index)
    {
        RequireType(index, LuauType.String, "a string");
        IntPtr pointer = LuauRuntime.NativeMethods.luau_bridge_call_arg_string(handle, index, out int length);
        if (pointer == IntPtr.Zero || length == 0)
        {
            return string.Empty;
        }

        var bytes = new byte[length];
        System.Runtime.InteropServices.Marshal.Copy(pointer, bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }

    public Vector3 GetVector(int index)
    {
        RequireType(index, LuauType.Vector, "a vector");
        int status = LuauRuntime.NativeMethods.luau_bridge_call_arg_vector(
            handle,
            index,
            out float x,
            out float y,
            out float z);
        if (status == 0)
        {
            throw TypeError(index, "a vector");
        }

        return new Vector3(x, y, z);
    }

    public double GetNumberOr(int index, double defaultValue)
    {
        if (index > ArgCount || GetType(index) == LuauType.Nil)
        {
            return defaultValue;
        }

        return GetNumber(index);
    }

    public bool GetBooleanOr(int index, bool defaultValue)
    {
        if (index > ArgCount || GetType(index) == LuauType.Nil)
        {
            return defaultValue;
        }

        return GetBoolean(index);
    }

    public string GetStringOr(int index, string defaultValue)
    {
        if (index > ArgCount || GetType(index) == LuauType.Nil)
        {
            return defaultValue;
        }

        return GetString(index);
    }

    public Vector3 GetVectorOr(int index, Vector3 defaultValue)
    {
        if (index > ArgCount || GetType(index) == LuauType.Nil)
        {
            return defaultValue;
        }

        return GetVector(index);
    }

    public void PushNil()
    {
        LuauRuntime.NativeMethods.luau_bridge_call_push_nil(handle);
    }

    public void PushBoolean(bool value)
    {
        LuauRuntime.NativeMethods.luau_bridge_call_push_boolean(handle, value ? 1 : 0);
    }

    public void PushNumber(double value)
    {
        LuauRuntime.NativeMethods.luau_bridge_call_push_number(handle, value);
    }

    public void PushString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        LuauRuntime.NativeMethods.luau_bridge_call_push_string(handle, bytes, bytes.Length);
    }

    // pushes a new table with the values at integer keys 1 to count, the shape Lua lists use
    public void PushNumberArray(double[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        LuauRuntime.NativeMethods.luau_bridge_call_push_number_array(handle, values, values.Length);
    }

    public void PushVector(Vector3 value)
    {
        LuauRuntime.NativeMethods.luau_bridge_call_push_vector(handle, value.X, value.Y, value.Z);
    }

    public int ReturnNil()
    {
        PushNil();
        return 1;
    }

    public int Return(bool value)
    {
        PushBoolean(value);
        return 1;
    }

    public int Return(double value)
    {
        PushNumber(value);
        return 1;
    }

    public int Return(string value)
    {
        PushString(value);
        return 1;
    }

    public int Return(Vector3 value)
    {
        PushVector(value);
        return 1;
    }

    public int Error(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        byte[] bytes = Encoding.UTF8.GetBytes(message);
        LuauRuntime.NativeMethods.luau_bridge_call_set_error(handle, bytes, bytes.Length);
        return -1;
    }

    private void RequireType(int index, LuauType expected, string description)
    {
        if (GetType(index) != expected)
        {
            throw TypeError(index, description);
        }
    }

    private LuauHostFunctionException TypeError(int index, string description)
    {
        LuauType actual = GetType(index);
        string actualName = actual.ToString().ToLowerInvariant();
        string message = functionName + ": argument " + index + " must be " + description + ", got " + actualName;
        return new LuauHostFunctionException(message);
    }

    private void ValidateIndex(int index)
    {
        if (index < 1 || index > ArgCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Luau argument indexes start at 1.");
        }
    }
}

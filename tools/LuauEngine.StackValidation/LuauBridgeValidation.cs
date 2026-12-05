using System.Runtime.InteropServices;
using System.Text;

namespace LuauEngine.StackValidation;

internal static class LuauBridgeValidation
{
    private const string LibraryName = "luau_bridge";

    public static ValidationResult Run()
    {
        try
        {
            var state = luau_bridge_create();
            if (state == IntPtr.Zero)
            {
                return ValidationResult.Fail("Luau VM bridge", "Could not create a Luau state.");
            }

            try
            {
                var error = new StringBuilder(512);
                var status = luau_bridge_execute_number(
                    state,
                    "return 6 * 7",
                    out var value,
                    out var hasNumber,
                    error,
                    error.Capacity);
                if (status != 0 || hasNumber == 0 || Math.Abs(value - 42.0) > 0.000001)
                {
                    return ValidationResult.Fail(
                        "Luau VM bridge",
                        $"Expected 42, got status {status}, value {value}, error '{error}'.");
                }

                error.Clear();
                var errorStatus = luau_bridge_execute_number(
                    state,
                    "local =",
                    out _,
                    out _,
                    error,
                    error.Capacity);
                if (errorStatus == 0 || error.Length == 0)
                {
                    return ValidationResult.Fail(
                        "Luau VM bridge",
                        "Invalid Luau source did not report a compile error.");
                }

                return ValidationResult.Pass(
                    "Luau VM bridge",
                    $"executed numeric result {value:0.#}; compile errors surface through the bridge");
            }
            finally
            {
                luau_bridge_destroy(state);
            }
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail("Luau VM bridge", exception.Message);
        }
    }

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr luau_bridge_create();

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern void luau_bridge_destroy(IntPtr state);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int luau_bridge_execute_number(
        IntPtr state,
        string source,
        out double numberResult,
        out int hasNumberResult,
        StringBuilder errorBuffer,
        int errorBufferLength);
}

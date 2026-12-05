using LuauEngine.StackValidation;

var results = new[]
{
    FixedTimestepValidation.Run(),
    SceneRenderingValidation.Run(),
    LuauBridgeValidation.Run(),
    LiteNetLibValidation.Run(),
    BepuPhysicsValidation.Run(),
    OpenAlAudioValidation.Run(),
};

foreach (var result in results)
{
    Console.WriteLine($"{(result.Passed ? "PASS" : "FAIL")} {result.Name}: {result.Details}");
}

return results.All(result => result.Passed) ? 0 : 1;

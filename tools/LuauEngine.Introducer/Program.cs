using LuauEngine.Introducer;
using LuauEngine.Networking;

const int UsageExitCode = 2;
const int StartFailedExitCode = 1;
const int PollIntervalMs = 10;

int port;
try
{
    port = IntroducerCommandLine.ParsePort(args);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    return UsageExitCode;
}

using NatIntroducer introducer = new();
try
{
    introducer.Start(port);
}
catch (InvalidOperationException exception)
{
    Console.Error.WriteLine(exception.Message);
    return StartFailedExitCode;
}

using CancellationTokenSource stopSource = new();
Console.CancelKeyPress += (_, eventArgs) =>
{
    // let the loop finish so the socket closes cleanly
    eventArgs.Cancel = true;
    stopSource.Cancel();
};

Console.WriteLine($"Introducer listening on UDP port {introducer.Port}. Press Ctrl+C to stop.");
while (!stopSource.IsCancellationRequested)
{
    introducer.Poll();
    Thread.Sleep(PollIntervalMs);
}

return 0;

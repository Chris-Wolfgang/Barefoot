namespace Wolfgang.Barefoot.Hosting.Tests.Unit;

/// <summary>
/// The tests that replace the process's console streams. They run one at a time and never beside
/// another test, because the streams belong to the whole process.
/// </summary>
[CollectionDefinition("Process console", DisableParallelization = true)]
public sealed class ProcessConsoleCollection;

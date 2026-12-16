using Xunit;

// The MassTransit in-memory harness shares transport state, so running multiple
// harnesses in parallel makes consumption flaky. Serialize this assembly.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

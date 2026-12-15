using Xunit;

// Serialize GPU-bound Direct2D/Direct3D11 scene test classes within this assembly
// so concurrent test threads never contend on the same GPU adapter during frame-time assertions.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

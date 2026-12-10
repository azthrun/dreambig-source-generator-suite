namespace RepoTooling.NewProduct;

/// <summary>What the maintainer asked <c>new-product</c> to create.</summary>
/// <param name="Name">Product name, which is also its package ID, e.g. <c>DreamBig.Foo</c>.</param>
/// <param name="ShortCode">Product short code, e.g. <c>FOO</c>.</param>
/// <param name="IncludeSample">Whether to create the optional sample project.</param>
public sealed record ProductRequest(string Name, string ShortCode, bool IncludeSample);

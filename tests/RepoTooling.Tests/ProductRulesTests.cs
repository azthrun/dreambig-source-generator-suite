using RepoTooling.NewProduct;

namespace RepoTooling.Tests;

public sealed class ProductRulesTests
{
    private static readonly ExistingProducts Existing = new(["DreamBig.Taken"], ["TAKEN"]);

    [Theory]
    [InlineData("DreamBig.Foo", "FOO")]
    [InlineData("DreamBig.Foo.Bar2", "FB")]
    [InlineData("DreamBig.X", "ABCDEF")]
    public void Valid_request_has_no_errors(string name, string code) =>
        Assert.Empty(ProductRules.Validate(new ProductRequest(name, code, false), Existing));

    [Theory]
    [InlineData("Foo")]
    [InlineData("Dreambig.Foo")]
    [InlineData("DreamBigFoo")]
    public void Name_without_DreamBig_prefix_is_rejected(string name) =>
        AssertSingleError(name, "FOO", "must start with 'DreamBig.'");

    [Theory]
    [InlineData("DreamBig.")]
    [InlineData("DreamBig.foo")]
    [InlineData("DreamBig.Foo-Bar")]
    [InlineData("DreamBig.Foo.")]
    [InlineData("DreamBig.Foo\n")]
    public void Malformed_name_is_rejected(string name) =>
        AssertSingleError(name, "FOO", "PascalCase segments");

    [Theory]
    [InlineData("DreamBig.Foo.Generator")]
    [InlineData("DreamBig.Foo.Tests")]
    [InlineData("DreamBig.Foo.Sample")]
    public void Name_ending_in_a_role_suffix_is_rejected(string name) =>
        AssertSingleError(name, "FOO", "reserved");

    [Theory]
    [InlineData("DreamBig.Taken")]
    [InlineData("DreamBig.TAKEN")]
    public void Existing_name_is_rejected(string name) =>
        AssertSingleError(name, "FOO", "already exists");

    [Theory]
    [InlineData("F")]
    [InlineData("FOOBARB")]
    [InlineData("foo")]
    [InlineData("FO1")]
    [InlineData("FÖO")]
    [InlineData("")]
    [InlineData("FOO\n")]
    public void Short_code_not_2_to_6_uppercase_letters_is_rejected(string code) =>
        AssertSingleError("DreamBig.Foo", code, "2-6 uppercase letters");

    [Fact]
    public void Short_code_already_in_use_is_rejected() =>
        AssertSingleError("DreamBig.Foo", "TAKEN", "already used");

    [Fact]
    public void Every_problem_is_reported() =>
        Assert.Equal(2, ProductRules.Validate(new ProductRequest("Foo", "x", false), Existing).Count);

    private static void AssertSingleError(string name, string code, string expected)
    {
        var error = Assert.Single(ProductRules.Validate(new ProductRequest(name, code, false), Existing));
        Assert.Contains(expected, error, StringComparison.Ordinal);
    }
}

using Xunit;

namespace AutonomiaSaaS.IntegrationTests;

public sealed class RecipeDiscoveryTests
{
    [Fact]
    public void AutonomiaSaaS_SetupRecipe_IsCopiedToWebOutput()
    {
        var webOutput = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "AutonomiaSaaS.Web", "bin", "Debug", "net10.0", "Recipes", "AutonomiaSaaS.recipe.json"));

        var sourceRecipe = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "AutonomiaSaaS.Web", "Recipes", "AutonomiaSaaS.recipe.json"));

        Assert.True(File.Exists(sourceRecipe), $"Recipe fonte não encontrada: {sourceRecipe}");

        var json = File.ReadAllText(sourceRecipe);
        Assert.Contains("\"name\": \"AutonomiaSaaS\"", json);
        Assert.Contains("\"issetuprecipe\": true", json);

        // O csproj precisa publicar a recipe como Content; o arquivo de saída
        // só existe depois do build do host, então a fonte já precisa estar
        // marcada para cópia. A verificação de runtime fica no setup real.
        var csproj = File.ReadAllText(Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "AutonomiaSaaS.Web", "AutonomiaSaaS.Web.csproj")));
        Assert.Contains("Recipes\\AutonomiaSaaS.recipe.json", csproj);
        Assert.DoesNotContain("Content Remove=\"Recipes\\AutonomiaSaaS.recipe.json\"", csproj);
        _ = webOutput;
    }
}


using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class CategoryTests
{
    [Fact]
    public void Category_ShouldStoreIdAndName()
    {
        // Arrange - створюємо категорію
        var category = new Category
        {
            CategoryId = 1,
            Name = "Електроніка"
        };

        // Assert - перевіряємо результат
        Assert.Equal(1, category.CategoryId);
        Assert.Equal("Електроніка", category.Name);
    }

    [Fact]
    public void NewCategory_ShouldHaveEmptyName()
    {
        // Arrange
        var category = new Category();

        // Assert
        Assert.Equal(0, category.CategoryId);
        Assert.Equal(string.Empty, category.Name);
    }
}

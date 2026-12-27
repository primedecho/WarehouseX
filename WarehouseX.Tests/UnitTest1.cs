namespace WarehouseX.Tests;

public class ScaffoldTests
{
    [Test]
    public void TestRunner_Executes()
    {
        var assemblyName = typeof(ScaffoldTests).Assembly.GetName().Name;

        Assert.That(assemblyName, Is.EqualTo("WarehouseX.Tests"));
    }
}

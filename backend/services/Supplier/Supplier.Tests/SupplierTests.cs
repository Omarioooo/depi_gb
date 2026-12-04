using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Supplier.Tests;

// shortcut: in-memory provider, so the Postgres unique key on supplier_products is not exercised.
public class SupplierTests
{
    private static SupplierDbContext NewDb() =>
        new(new DbContextOptionsBuilder<SupplierDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static SupplierRequest Request(string name = "Acme", string? email = "sales@acme.test", string? phone = "+20 100 000 0000") =>
        new(name, "Mona", email, phone, "Cairo");

    [Theory]
    [InlineData("", null, null, "invalid_name")]
    [InlineData("Acme", "not-an-email", null, "invalid_email")]
    [InlineData("Acme", "Name <a@b.test>", null, "invalid_email")]
    [InlineData("Acme", null, "call me", "invalid_phone")]
    public void Invalid_requests_are_rejected(string name, string? email, string? phone, string code)
    {
        Assert.Equal(code, SupplierService.Validate(Request(name, email, phone))?.Code);
    }

    [Fact]
    public void Optional_fields_may_be_empty()
    {
        Assert.Null(SupplierService.Validate(new SupplierRequest("Acme", null, "", " ", null)));
    }

    [Fact]
    public async Task Deactivated_supplier_is_kept_and_cannot_get_new_products()
    {
        using var db = NewDb();
        var service = new SupplierService(db);
        var supplier = await service.CreateAsync(Request(), "manager", default);

        Assert.True(await service.DeactivateAsync(supplier.Id, "manager", default));

        Assert.False((await service.GetAsync(supplier.Id, default))!.IsActive);
        Assert.Equal(LinkResult.SupplierInactive, await service.LinkProductAsync(supplier.Id, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Linking_the_same_product_twice_keeps_one_link_and_filters_the_list()
    {
        using var db = NewDb();
        var service = new SupplierService(db);
        var acme = await service.CreateAsync(Request("Acme"), null, default);
        await service.CreateAsync(Request("Beta"), null, default);
        var product = Guid.NewGuid();

        Assert.Equal(LinkResult.Linked, await service.LinkProductAsync(acme.Id, product, default));
        Assert.Equal(LinkResult.Linked, await service.LinkProductAsync(acme.Id, product, default));

        Assert.Equal([product], await service.ListProductIdsAsync(acme.Id, default));
        var bySupplierOfProduct = await service.ListAsync(1, 20, null, null, product, default);
        Assert.Equal("Acme", Assert.Single(bySupplierOfProduct.Items).Name);
    }

    [Fact]
    public async Task Search_ignores_case_across_name_contact_and_email()
    {
        using var db = NewDb();
        var service = new SupplierService(db);
        await service.CreateAsync(Request("Acme"), null, default);
        await service.CreateAsync(new SupplierRequest("Beta", "Omar", "omar@beta.test", null, null), null, default);

        Assert.Equal("Beta", Assert.Single((await service.ListAsync(1, 20, "OMAR", null, null, default)).Items).Name);
        Assert.Equal("Acme", Assert.Single((await service.ListAsync(1, 20, "acm", null, null, default)).Items).Name);
    }
}

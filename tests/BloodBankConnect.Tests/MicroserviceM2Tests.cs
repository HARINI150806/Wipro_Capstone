using System.Text;
using System.Text.Json;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Enums;
using BloodBankConnect.Contracts.Events;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.InventoryService.Api.Data;
using BloodBankConnect.InventoryService.Api.Services;
using BloodBankConnect.RequestService.Api.Data;
using BloodBankConnect.RequestService.Api.Models;
using BloodBankConnect.RequestService.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace BloodBankConnect.Tests;

public class MicroserviceM2Tests
{
    [Fact]
    public async Task InventoryDomainService_GetStockSummaryAsync_ReturnsCachedDataWhenPresent()
    {
        var cachedSummary = new List<BloodGroupStockSummaryDto>
        {
            new() { BloodGroupId = 8, GroupCode = "O-", AvailableUnits = 12 }
        };
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(cachedSummary));

        var cacheMock = new Mock<IDistributedCache>();
        cacheMock.Setup(c => c.GetAsync("bloodbank:stock-summary", It.IsAny<CancellationToken>()))
            .ReturnsAsync(bytes);

        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=localhost;Database=Unused;")
            .Options;
        await using var db = new InventoryDbContext(options);

        var service = new InventoryDomainService(db, cacheMock.Object, NullLogger<InventoryDomainService>.Instance);
        var result = await service.GetStockSummaryAsync();

        Assert.Single(result);
        Assert.Equal("O-", result[0].GroupCode);
        Assert.Equal(12, result[0].AvailableUnits);
    }

    [Fact]
    public async Task SecurityHeadersMiddleware_AddsRequiredSecurityHeaders()
    {
        var context = new DefaultHttpContext();
        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"].ToString());
        Assert.Contains("default-src 'self'", context.Response.Headers["Content-Security-Policy"].ToString());
    }

    [Fact]
    public void OutputEncodingHelper_EncodesPotentialXssScript()
    {
        var encoded = OutputEncodingHelper.EncodeForHtml("<script>alert('xss')</script>");

        Assert.DoesNotContain("<script>", encoded);
        Assert.Contains("&lt;script&gt;", encoded);
    }

    [Fact]
    public void RegisterDonorDto_Validation_RejectsUnderageDonor()
    {
        var dto = new RegisterDonorDto
        {
            FullName = "Underage User",
            Email = "u@example.com",
            Phone = "9876543210",
            DateOfBirth = DateTime.Today.AddYears(-15),
            City = "Chennai",
            BloodGroupId = 1
        };

        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        var isValid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            dto, new System.ComponentModel.DataAnnotations.ValidationContext(dto), results, true);

        Assert.False(isValid);
    }
}

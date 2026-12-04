using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text;
using System.Text.Json;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Gateway;
using BloodBankConnect.Web.Services.Implementations;
using BloodBankConnect.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Moq;

namespace BloodBankConnect.Tests;

public class RegistrationSignUpTests
{
    [Fact]
    public async Task GatewayDonorService_RegisterDonorWithPassword_SendsPasswordToGateway()
    {
        RegisterDonorDto? capturedPayload = null;
        var handler = new StubHttpMessageHandler(async req =>
        {
            Assert.Equal(HttpMethod.Post, req.Method);
            Assert.EndsWith("gateway/donors", req.RequestUri!.ToString());

            var body = await req.Content!.ReadAsStringAsync();
            capturedPayload = JsonSerializer.Deserialize<RegisterDonorDto>(body, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            var responseDto = new DonorDto { DonorId = 42, FullName = "Meera Nair", Email = "meera@example.com" };
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(JsonSerializer.Serialize(responseDto), Encoding.UTF8, "application/json")
            };
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5200/") };
        var service = new GatewayDonorService(client);
        var donor = new Donor
        {
            FullName = "Meera Nair",
            Email = "meera@example.com",
            Phone = "9876543210",
            DateOfBirth = new DateTime(1998, 4, 10),
            City = "Bengaluru",
            BloodGroupId = 1,
            IsEligible = true
        };

        var result = await service.RegisterDonorAsync(donor, "Donor@123");

        Assert.Equal(42, result.DonorId);
        Assert.NotNull(capturedPayload);
        Assert.Equal("Donor@123", capturedPayload!.Password);
        Assert.Equal("meera@example.com", capturedPayload.Email);
    }

    [Fact]
    public async Task GatewayAuthService_RegisterHospital_PostsToRequestHospitalsEndpoint()
    {
        RegisterHospitalDto? capturedPayload = null;
        var handler = new StubHttpMessageHandler(async req =>
        {
            Assert.Equal(HttpMethod.Post, req.Method);
            Assert.EndsWith("gateway/requests/hospitals", req.RequestUri!.ToString());

            var body = await req.Content!.ReadAsStringAsync();
            capturedPayload = JsonSerializer.Deserialize<RegisterHospitalDto>(body, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            var created = new HospitalDto { HospitalId = 7, Name = "Apollo Care", LicenseNumber = "LIC-7788" };
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(JsonSerializer.Serialize(created), Encoding.UTF8, "application/json")
            };
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5200/") };
        var service = new GatewayAuthService(client, new HttpContextAccessor());
        var hospital = new Hospital
        {
            Name = "Apollo Care",
            LicenseNumber = "LIC-7788",
            City = "Hyderabad",
            Address = "12 Jubilee Hills Road",
            ContactPhone = "040-22223333"
        };

        await service.RegisterHospitalAsync(hospital, "apollo@hospital.org", "Hospital@123");

        Assert.NotNull(capturedPayload);
        Assert.Equal("Apollo Care", capturedPayload!.Name);
        Assert.Equal("LIC-7788", capturedPayload.LicenseNumber);
        Assert.Equal("apollo@hospital.org", capturedPayload.Email);
        Assert.Equal("Hospital@123", capturedPayload.Password);
    }

    [Fact]
    public async Task GatewayAuthService_RegisterHospitalConflict_ThrowsDuplicateEntityException()
    {
        var handler = new StubHttpMessageHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)));

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5200/") };
        var service = new GatewayAuthService(client, new HttpContextAccessor());
        var hospital = new Hospital
        {
            Name = "City General",
            LicenseNumber = "LIC-0001",
            City = "Chennai",
            Address = "100 Main St",
            ContactPhone = "044-11112222"
        };

        await Assert.ThrowsAsync<DuplicateEntityException>(() =>
            service.RegisterHospitalAsync(hospital, "citygeneral@bloodbankconnect.local", "Hospital@123"));
    }

    [Fact]
    public async Task DonorService_RegisterDonorWithoutPassword_RemainsBackwardCompatible()
    {
        var repoMock = new Mock<IDonorRepository>();
        repoMock.Setup(r => r.GetByEmailAsync("legacy@donor.org")).ReturnsAsync((Donor?)null);
        repoMock.Setup(r => r.AddAsync(It.IsAny<Donor>())).Returns(Task.CompletedTask);
        repoMock.Setup(r => r.SaveChangesAsync()).ReturnsAsync(1);

        var service = new BloodBankConnect.Web.Services.Implementations.DonorService(repoMock.Object);
        var donor = new Donor
        {
            FullName = "Legacy Donor",
            Email = "legacy@donor.org",
            Phone = "9876543210",
            DateOfBirth = new DateTime(1994, 8, 20),
            City = "Pune",
            BloodGroupId = 3,
            IsEligible = true
        };

        var saved = await service.RegisterDonorAsync(donor);

        Assert.Null(saved.UserAccountId);
        repoMock.Verify(r => r.AddAsync(It.Is<Donor>(d => d.Email == "legacy@donor.org")), Times.Once);
        repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public void SignUpViewModelsAndDtos_ValidatePasswordRules()
    {
        var validHospitalVm = new RegisterHospitalViewModel
        {
            Name = "Sunrise Medical Center",
            LicenseNumber = "LIC-9012",
            City = "Kochi",
            Address = "45 MG Road, Kochi",
            ContactPhone = "0484-2345678",
            Email = "intake@sunrisemed.org",
            Password = "Hospital@123",
            ConfirmPassword = "Hospital@123"
        };

        var validResults = ValidateObject(validHospitalVm);
        Assert.Empty(validResults);

        var mismatchedHospitalVm = new RegisterHospitalViewModel
        {
            Name = "Sunrise Medical Center",
            LicenseNumber = "LIC-9012",
            City = "Kochi",
            Address = "45 MG Road, Kochi",
            ContactPhone = "0484-2345678",
            Email = "intake@sunrisemed.org",
            Password = "Hospital@123",
            ConfirmPassword = "Different@123"
        };

        var mismatchResults = ValidateObject(mismatchedHospitalVm);
        Assert.Contains(mismatchResults, r => r.MemberNames.Contains(nameof(RegisterHospitalViewModel.ConfirmPassword)));

        var shortPasswordDto = new RegisterDonorDto
        {
            FullName = "Test Donor",
            Email = "test@donor.org",
            Phone = "9876543210",
            DateOfBirth = new DateTime(1996, 1, 1),
            City = "Chennai",
            BloodGroupId = 1,
            Password = "123"
        };

        var shortPasswordResults = ValidateObject(shortPasswordDto);
        Assert.Contains(shortPasswordResults, r => r.MemberNames.Contains(nameof(RegisterDonorDto.Password)));
    }

    private static List<ValidationResult> ValidateObject(object instance)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(instance);
        Validator.TryValidateObject(instance, context, results, validateAllProperties: true);
        return results;
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) =>
            _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            _responder(request);
    }
}

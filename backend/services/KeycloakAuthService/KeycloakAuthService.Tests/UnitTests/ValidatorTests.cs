using KeycloakAuthService.Application.DTOs;
using KeycloakAuthService.Application.Validators;

namespace KeycloakAuthService.Tests.UnitTests;

public class ValidatorTests
{
    private readonly RegisterRequestValidator _register = new();
    private readonly UpdateUserRequestValidator _updateUser = new();

    [Theory]
    [InlineData("  ab  ")]
    [InlineData("")]
    [InlineData("   ")]
    public void Register_rejects_invalid_username(string username)
    {
        var result = _register.Validate(ValidRegister(username));

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == nameof(RegisterRequest.Username));
    }

    [Fact]
    public void Register_rejects_short_password()
    {
        var result = _register.Validate(ValidRegister(password: "short"));

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == nameof(RegisterRequest.Password));
    }

    [Fact]
    public void Register_accepts_valid_request()
    {
        var result = _register.Validate(ValidRegister());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UpdateUser_contract_has_no_username_property()
    {
        Assert.Null(typeof(UpdateUserRequest).GetProperty("Username"));
    }

    [Fact]
    public void UpdateUser_accepts_valid_request()
    {
        var result = _updateUser.Validate(new UpdateUserRequest
        {
            Email = "jane@example.com",
            FirstName = "Jane",
            LastName = "Doe"
        });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void UpdateUser_rejects_invalid_email(string email)
    {
        var result = _updateUser.Validate(new UpdateUserRequest { Email = email });

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == nameof(UpdateUserRequest.Email));
    }

    [Fact]
    public void UpdateUser_accepts_request_without_email()
    {
        var result = _updateUser.Validate(new UpdateUserRequest
        {
            FirstName = "Jane",
            LastName = "Doe"
        });

        Assert.True(result.IsValid);
        Assert.DoesNotContain(
            result.Errors,
            failure => failure.PropertyName == nameof(UpdateUserRequest.Email));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateUser_rejects_empty_or_whitespace_email_when_provided(string email)
    {
        var result = _updateUser.Validate(new UpdateUserRequest { Email = email });

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == nameof(UpdateUserRequest.Email));
    }

    [Fact]
    public void UpdateUser_rejects_names_longer_than_100_characters()
    {
        var result = _updateUser.Validate(new UpdateUserRequest
        {
            Email = "jane@example.com",
            FirstName = new string('a', 101),
            LastName = new string('b', 101)
        });

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == nameof(UpdateUserRequest.FirstName));
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == nameof(UpdateUserRequest.LastName));
    }

    private static RegisterRequest ValidRegister(
        string username = "jane",
        string password = "Password_123!") => new()
    {
        Username = username,
        Email = "jane@example.com",
        Password = password
    };
}

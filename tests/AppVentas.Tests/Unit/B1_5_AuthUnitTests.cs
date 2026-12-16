using System.Security.Claims;
using AppVentas.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace AppVentas.Tests.Unit;

// F1/B1.5 · Teléfonos, política de contraseñas, clave de /dev/api y permisos.
public class B1_5_AuthUnitTests
{
    private static PasswordPolicy Policy(int min = 10) => new(Options.Create(new AuthOptions { MinPasswordLength = min }));

    [Theory]
    [InlineData("5512345678", "+525512345678")]
    [InlineData("55 1234 5678", "+525512345678")]
    [InlineData("(55) 1234-5678", "+525512345678")]
    [InlineData("525512345678", "+525512345678")]
    [InlineData("+52 55 1234 5678", "+525512345678")]
    [InlineData("+14155550123", "+14155550123")]
    public void PhoneNumber_Normaliza_AE164(string input, string expected)
    {
        Assert.True(PhoneNumber.TryNormalize(input, out var e164));
        Assert.Equal(expected, e164);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("551234567")]
    [InlineData("55123456789")]
    [InlineData("+0123456789")]
    [InlineData("55a2345678")]
    [InlineData("+5255123456789012345")]
    public void PhoneNumber_Invalido_SeRechaza(string? input)
    {
        Assert.False(PhoneNumber.TryNormalize(input, out _));
    }

    [Fact]
    public void PhoneNumber_Mask_OcultaElCentro()
    {
        Assert.Equal("+52******5678", PhoneNumber.Mask("+525512345678"));
        Assert.Equal("***", PhoneNumber.Mask(null));
    }

    [Theory]
    [InlineData("una frase larga")]
    [InlineData("tacos al pastor 2026")]
    [InlineData("Ñandú-feliz!")]
    public void PasswordPolicy_FrasesValidas_SinErrores(string password)
    {
        Assert.Empty(Policy().Validate(password));
    }

    [Theory]
    [InlineData(null, "Escribe una contraseña.")]
    [InlineData("corta", "al menos 10")]
    [InlineData("1234567890", "muy común")]
    [InlineData("Contraseña123", "muy común")]
    [InlineData("aaaaaaaaaaaa", "muy común")]
    [InlineData("abababababab", "muy común")]
    public void PasswordPolicy_Rechaza_ConMensajeEnEspanol(string? password, string expected)
    {
        Assert.Contains(Policy().Validate(password), e => e.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void PasswordPolicy_RechazaElPropioTelefono()
    {
        Assert.Contains(Policy().Validate("mi5512345678", "+525512345678"), e => e.Contains("teléfono", StringComparison.Ordinal));
    }

    [Fact]
    public void PasswordPolicy_MinimoNuncaMenorA8()
    {
        Assert.Equal(8, Policy(4).MinLength);
        Assert.NotEmpty(Policy(4).Validate(new string('x', 129)));
    }

    [Theory]
    [InlineData("clave-secreta", "clave-secreta", true)]
    [InlineData("clave-secreta", "clave-secretA", false)]
    [InlineData("clave-secreta", "", false)]
    [InlineData("", "", false)]
    [InlineData(null, "x", false)]
    public void DevApiKey_Matches(string? configured, string? provided, bool expected)
    {
        Assert.Equal(expected, DevApiKeyAuthentication.Matches(configured, provided));
    }

    [Fact]
    public void Permissions_All_TieneLosCodigosEsperadosSinRepetir()
    {
        // B1.5 definió 12; B3.1 agregó Orders.Cancel. Se compara por nombre para que un permiso nuevo sea explícito.
        string[] expected =
        [
            "Admin.Access", "Catalog.Edit", "Catalog.View", "Dev.Access", "Logs.View", "Orders.Cancel", "Orders.Confirm",
            "Orders.Deliver", "Orders.View", "Roles.Manage", "Settings.Manage", "Stats.View", "Users.Manage",
        ];
        Assert.Equal(expected, Permissions.All);
        Assert.Equal(Permissions.All.Count, Permissions.All.Distinct().Count());
    }

    [Fact]
    public async Task PermissionPolicyProvider_CreaPoliticaConElRequisito()
    {
        var provider = new PermissionPolicyProvider(Options.Create(new AuthorizationOptions()));
        var policy = await provider.GetPolicyAsync(PermissionPolicy.PolicyName(Permissions.Orders.Confirm));

        Assert.NotNull(policy);
        var requirement = Assert.Single(policy.Requirements.OfType<PermissionRequirement>());
        Assert.Equal("Orders.Confirm", requirement.Permission);
        Assert.Contains(DevApiKeyAuthentication.Scheme, policy.AuthenticationSchemes);
    }

    [Theory]
    [InlineData("Dev.Access", true)]
    [InlineData("Users.Manage", false)]
    public async Task PermissionHandler_ExigeElClaim(string has, bool expected)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthClaims.Permission, has)], "Test"));
        var requirement = new PermissionRequirement("Dev.Access");
        var context = new AuthorizationHandlerContext([requirement], user, null);

        await new PermissionHandler().HandleAsync(context);

        Assert.Equal(expected, context.HasSucceeded);
    }

    [Fact]
    public void HasPermission_UsaElNombreDePolitica()
    {
        Assert.Equal("perm:Logs.View", new HasPermissionAttribute(Permissions.Logs.View).Policy);
    }
}

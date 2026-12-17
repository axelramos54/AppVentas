using System.Security.Claims;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Settings;
using Microsoft.Extensions.Options;

namespace AppVentas.Tests.Unit;

// F4/B4.1 · Reglas del registro de clientes y de los ajustes de /admin/configuracion (sin BD).
public class B4_1_CustomerAccountUnitTests
{
    private static readonly PasswordPolicy Policy = new(Options.Create(new AuthOptions()));

    private static RegisterInput Valid() => new("Ana López", "55 1234 5678", null, "una frase larga de prueba", true);

    [Fact]
    public void Validate_RegistroValido_SinErrores()
    {
        Assert.Empty(RegisterRules.Validate(Valid(), Policy));
        Assert.Empty(RegisterRules.Validate(Valid() with { Email = "ana@correo.mx" }, Policy));
    }

    [Fact]
    public void Validate_DatosInvalidos_ErrorEnCadaCampo()
    {
        var errors = RegisterRules.Validate(new RegisterInput(" ", "123", "ana@", "corta", false), Policy);

        Assert.Contains(errors, e => e.Field == RegisterField.FullName);
        Assert.Contains(errors, e => e.Field == RegisterField.Phone);
        Assert.Contains(errors, e => e.Field == RegisterField.Email);
        Assert.Contains(errors, e => e.Field == RegisterField.Password);
        Assert.Contains(errors, e => e.Field == RegisterField.AcceptsPrivacy);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("__dev__ alguien")]
    public void Validate_NombreInvalido_ErrorEnNombre(string name) =>
        Assert.Contains(RegisterRules.Validate(Valid() with { FullName = name }, Policy), e => e.Field == RegisterField.FullName);

    [Theory]
    [InlineData("sin-arroba")]
    [InlineData("a@b")]
    [InlineData("a@b.")]
    [InlineData("__dev__x@check.mx")]
    public void Validate_CorreoInvalido_ErrorEnCorreo(string email) =>
        Assert.Contains(RegisterRules.Validate(Valid() with { Email = email }, Policy), e => e.Field == RegisterField.Email);

    [Fact]
    public void Validate_CorreoDevConPermisoDeChecks_SePermite() =>
        Assert.Empty(RegisterRules.Validate(Valid() with { FullName = "__dev__ Cliente", Email = "__dev__x@check.mx" }, Policy, allowDevData: true));

    [Fact]
    public void Validate_ContrasenaConElTelefono_Rechazada() =>
        Assert.Contains(RegisterRules.Validate(Valid() with { Password = "mi numero 5512345678" }, Policy), e => e.Field == RegisterField.Password);

    [Fact]
    public void Normalize_NombreYCorreo()
    {
        Assert.Equal("Ana María López", RegisterRules.NormalizeName("  Ana   María\tLópez "));
        Assert.Equal("ana@correo.mx", RegisterRules.NormalizeEmail("  Ana@Correo.MX "));
        Assert.Null(RegisterRules.NormalizeEmail("   "));
        Assert.Null(RegisterRules.NormalizeName(null));
    }

    [Fact]
    public void DisplayNameOf_PrimeraPalabraONull()
    {
        var withName = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.GivenName, "Ana López")], "t"));
        Assert.Equal("Ana", AuthClaims.DisplayNameOf(withName));
        Assert.Null(AuthClaims.DisplayNameOf(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Theory]
    [InlineData("002010077777777771", true)]
    [InlineData("002010077777777772", false)]
    [InlineData("12345678901234567", false)]
    public void IsValidClabe_DigitoVerificador(string clabe, bool expected) => Assert.Equal(expected, SettingRules.IsValidClabe(clabe));

    [Fact]
    public void Check_Clabe_NormalizaYValida()
    {
        Assert.Equal("002010077777777771", SettingRules.Check(SiteSettingKeys.TransferClabe, "002 010 07777777777 1").Value);
        Assert.False(SettingRules.Check(SiteSettingKeys.TransferClabe, "002010077777777772").IsValid);
        Assert.False(SettingRules.Check(SiteSettingKeys.TransferClabe, "0020100777").IsValid);
    }

    [Theory]
    [InlineData("4111 1111 1111 1111", "4111111111111111")]
    [InlineData("4111-1111-1111-1111", "4111111111111111")]
    public void Check_TarjetaValida_SoloDigitos(string input, string expected) =>
        Assert.Equal(expected, SettingRules.Check(SiteSettingKeys.TransferCard, input).Value);

    [Theory]
    [InlineData("4111 1111 1111 1112")]
    [InlineData("4111 1111 1111")]
    [InlineData("4111 1111 1111 111a")]
    public void Check_TarjetaInvalida_Error(string input) => Assert.False(SettingRules.Check(SiteSettingKeys.TransferCard, input).IsValid);

    [Theory]
    [InlineData("55 1234 5678", "5512345678")]
    [InlineData("+52 (55) 1234-5678", "5512345678")]
    [InlineData("525512345678", "5512345678")]
    public void Check_WhatsAppValido_DiezDigitos(string input, string expected) =>
        Assert.Equal(expected, SettingRules.Check(SiteSettingKeys.SupportWhatsApp, input).Value);

    [Theory]
    [InlineData("5512345")]
    [InlineData("15512345678")]
    [InlineData("55 1234 567x")]
    public void Check_WhatsAppInvalido_Error(string input) => Assert.False(SettingRules.Check(SiteSettingKeys.SupportWhatsApp, input).IsValid);

    [Fact]
    public void Check_VacioEsNull_YTextoLargoConservaParrafos()
    {
        Assert.True(SettingRules.Check(SiteSettingKeys.TransferCard, "  ") is { IsValid: true, Value: null });
        Assert.Equal("## Uno\nDos", SettingRules.Check(SiteSettingKeys.PrivacyNotice, " ## Uno\r\nDos ").Value);
        Assert.Equal("Banco Uno", SettingRules.Check(SiteSettingKeys.TransferBank, "Banco\nUno").Value);
    }

    [Fact]
    public void Check_TextoDemasiadoLargo_Error()
    {
        Assert.False(SettingRules.Check(SiteSettingKeys.PrivacyNotice, new string('a', SettingRules.MaxLength + 1)).IsValid);
        Assert.True(SettingRules.Check(SiteSettingKeys.PrivacyNotice, new string('a', SettingRules.MaxLength)).IsValid);
        Assert.False(SettingRules.Check(SiteSettingKeys.TransferBank, new string('a', SettingRules.ShortMaxLength + 1)).IsValid);
    }
}

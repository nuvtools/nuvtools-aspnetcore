using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using NuvTools.AspNetCore.Blazor.MudBlazor.Brazil.Converters;
using NuvTools.AspNetCore.Blazor.MudBlazor.Converters;
using NuvTools.AspNetCore.Blazor.MudBlazor.Mercosul.Converters;
using NuvTools.AspNetCore.Blazor.MudBlazor.UnitedStates.Converters;
using NuvTools.AspNetCore.Blazor.MudBlazor.Validators;

namespace NuvTools.AspNetCore.Tests.MudBlazor;

[TestFixture]
public class PatternStringConverterTests
{
    [TestCase("11999998888", "(11) 99999-8888")]
    [TestCase("(11) 99999-8888", "(11) 99999-8888")]
    [TestCase("119", "(11) 9")]
    [TestCase("1", "(1")]
    [TestCase("11999998888777", "(11) 99999-8888")]
    public void Convert_FormatsForDisplay(string input, string expected)
    {
        var converter = new PatternStringConverter("(NN) NNNNN-NNNN");

        Assert.That(converter.Convert(input), Is.EqualTo(expected));
    }

    [TestCase("(11) 99999-8888", "11999998888")]
    [TestCase("11a99", "1199")]
    public void ConvertBack_NormalizesForStorage(string input, string expected)
    {
        var converter = new PatternStringConverter("(NN) NNNNN-NNNN");

        Assert.That(converter.ConvertBack(input), Is.EqualTo(expected));
    }

    [TestCase(null, null)]
    [TestCase("", "")]
    [TestCase("abc", null)]
    public void Format_EmptyOrInvalid(string? input, string? expected)
    {
        Assert.That(new PatternStringConverter("NNN").Format(input), Is.EqualTo(expected));
    }

    [Test]
    public void Format_SkipsCharactersThatDoNotFitThePattern()
    {
        // L then N: "1" is skipped until a letter arrives.
        Assert.That(new PatternStringConverter("LN").Format("1a2"), Is.EqualTo("A2"));
    }

    [Test]
    public void Format_UpperCasesByDefault_AndCanKeepCase()
    {
        Assert.That(new PatternStringConverter("LLL").Format("abc"), Is.EqualTo("ABC"));
        Assert.That(new PatternStringConverter("LLL", toUpperCase: false).Format("abc"), Is.EqualTo("abc"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    public void Constructor_BlankPattern_Throws(string? pattern)
    {
        Assert.That(() => new PatternStringConverter(pattern!), Throws.InstanceOf<ArgumentException>());
    }
}

[TestFixture]
public class DocumentConverterTests
{
    [TestCase("11999998888", "(11) 99999-8888")]
    [TestCase("1133334444", "(11) 3333-4444")]
    [TestCase("+55 (11) 99999-8888", "(55) 11999-9988")]
    public void Brazil_FormatPhone_DetectsMobileOrLandline(string input, string expected)
    {
        Assert.That(BrazilianDocumentConverters.FormatPhone(input), Is.EqualTo(expected));
    }

    [Test]
    public void Brazil_Formats()
    {
        Assert.Multiple(() =>
        {
            Assert.That(BrazilianDocumentConverters.FormatCpf("12345678900"), Is.EqualTo("123.456.789-00"));
            Assert.That(BrazilianDocumentConverters.FormatCnpj("12345678000190"), Is.EqualTo("12.345.678/0001-90"));
            Assert.That(BrazilianDocumentConverters.FormatCnpj("12abc34501de35"), Is.EqualTo("12.ABC.345/01DE-35"));
            Assert.That(BrazilianDocumentConverters.FormatCep("01310100"), Is.EqualTo("01310-100"));
            Assert.That(BrazilianDocumentConverters.FormatMobilePhone("11999998888"), Is.EqualTo("(11) 99999-8888"));
            Assert.That(BrazilianDocumentConverters.FormatLandlinePhone("1133334444"), Is.EqualTo("(11) 3333-4444"));
        });
    }

    [TestCase("123.456.789-00", "123.456.789-00")]
    [TestCase("12345678000190", "12.345.678/0001-90")]
    [TestCase("12.ABC.345/01DE-35", "12.ABC.345/01DE-35")]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void Brazil_FormatCpfOrCnpj_DetectsByLength(string? input, string? expected)
    {
        Assert.That(BrazilianDocumentConverters.FormatCpfOrCnpj(input), Is.EqualTo(expected));
    }

    [Test]
    public void Brazil_CnpjCheckDigits_AreNumericOnly()
    {
        Assert.That(BrazilianDocumentConverters.FormatCnpj("12ABC34501DEAB"), Is.EqualTo("12.ABC.345/01DE"));
    }

    [Test]
    public void UnitedStates_Formats()
    {
        Assert.Multiple(() =>
        {
            Assert.That(USDocumentConverters.FormatPhone("5551234567"), Is.EqualTo("(555) 123-4567"));
            Assert.That(USDocumentConverters.FormatMobilePhone("5551234567"), Is.EqualTo("(555) 123-4567"));
            Assert.That(USDocumentConverters.FormatLandlinePhone("5551234567"), Is.EqualTo("(555) 123-4567"));
            Assert.That(USDocumentConverters.FormatSsn("123456789"), Is.EqualTo("123-45-6789"));
            Assert.That(USDocumentConverters.FormatZipCode("902101234"), Is.EqualTo("90210"));
            Assert.That(USDocumentConverters.FormatZipCodePlus4("902101234"), Is.EqualTo("90210-1234"));
        });
    }

    [TestCase("abc1d23", "ABC-1D23")]
    [TestCase("ABC1234", "ABC-1234")]
    [TestCase("1ABC", "ABC")]
    public void Mercosul_FormatLicensePlate(string input, string expected)
    {
        Assert.That(MercosulDocumentConverters.FormatLicensePlate(input), Is.EqualTo(expected));
    }
}

[TestFixture]
public class SimpleConverterTests
{
    [TestCase("abc", "ABC")]
    [TestCase(null, null)]
    public void UpperCaseConverter_BothDirections(string? input, string? expected)
    {
        var converter = new UpperCaseConverter();

        Assert.That(converter.Convert(input), Is.EqualTo(expected));
        Assert.That(converter.ConvertBack(input), Is.EqualTo(expected));
    }

    [TestCase("1hgcm82633a0O4352", "1HGCM82633A04352")]
    [TestCase("iOq", "")]
    [TestCase(null, null)]
    [TestCase("", "")]
    public void VinConverter_RemovesIOQAndUpperCases(string? input, string? expected)
    {
        var converter = new VinConverter();

        Assert.That(VinConverter.FormatVin(input), Is.EqualTo(expected));
        Assert.That(converter.Convert(input), Is.EqualTo(expected));
        Assert.That(converter.ConvertBack(input), Is.EqualTo(expected));
    }
}

[TestFixture]
public class VinKeyboardValidatorTests
{
    [TestCase("I", true)]
    [TestCase("o", true)]
    [TestCase("q", true)]
    [TestCase("A", false)]
    [TestCase("1", false)]
    [TestCase("Backspace", false)]
    public void OnKeyDown_BlocksOnlyIOQ(string key, bool blocked)
    {
        var validator = new VinKeyboardValidator();

        validator.OnKeyDown(new KeyboardEventArgs { Key = key });

        Assert.That(validator.IsKeyBlocked, Is.EqualTo(blocked));
        Assert.That(VinKeyboardValidator.IsValidVinKey(key), Is.EqualTo(!blocked));
    }

    [Test]
    public void OnKeyDown_ValidKeyAfterBlockedKey_Unblocks()
    {
        var validator = new VinKeyboardValidator();

        validator.OnKeyDown(new KeyboardEventArgs { Key = "I" });
        validator.OnKeyDown(new KeyboardEventArgs { Key = "A" });

        Assert.That(validator.IsKeyBlocked, Is.False);
    }
}

[TestFixture]
public class MudFormValidatorBaseTests
{
    private sealed class Customer
    {
        public string? Name { get; set; }
        public string? Email { get; set; }
    }

    private sealed class CustomerValidator : MudFormValidatorBase<Customer>
    {
        public CustomerValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");
            RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required")
                                 .EmailAddress().WithMessage("Email is invalid");
        }
    }

    [Test]
    public async Task ValidatePropertyAsync_ValidatesOnlyTheRequestedProperty()
    {
        var validator = new CustomerValidator();
        var model = new Customer { Name = null, Email = "bad" };

        var errors = await validator.ValidatePropertyAsync(model, nameof(Customer.Email));

        Assert.That(errors, Is.EqualTo(new[] { "Email is invalid" }));
    }

    [Test]
    public async Task ValidatePropertyAsync_ValidProperty_ReturnsEmpty()
    {
        var validator = new CustomerValidator();
        var model = new Customer { Name = "Ana", Email = "bad" };

        Assert.That(await validator.ValidatePropertyAsync(model, nameof(Customer.Name)), Is.Empty);
    }

    [Test]
    public async Task ValidatePropertyAsync_ReturnsEveryFailureOfTheProperty()
    {
        var validator = new CustomerValidator();

        var errors = await validator.ValidatePropertyAsync(new Customer(), nameof(Customer.Email));

        Assert.That(errors, Does.Contain("Email is required"));
    }
}

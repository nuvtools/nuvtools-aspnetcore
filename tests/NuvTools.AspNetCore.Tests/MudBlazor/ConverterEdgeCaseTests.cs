using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using NuvTools.AspNetCore.Blazor.MudBlazor.Brazil.Converters;
using NuvTools.AspNetCore.Blazor.MudBlazor.Converters;
using NuvTools.AspNetCore.Blazor.MudBlazor.Mercosul.Converters;
using NuvTools.AspNetCore.Blazor.MudBlazor.UnitedStates.Converters;
using NuvTools.AspNetCore.Blazor.MudBlazor.Validators;

namespace NuvTools.AspNetCore.Tests.MudBlazor;

[TestFixture]
public class PatternStringConverterEdgeCaseTests
{
    [TestCase("AAA-AAA", "ab1cd2", "AB1-CD2")]
    [TestCase("AAA-AAA", "a-b-c", "ABC")]
    [TestCase("LLL-NNNN", "abc", "ABC")]
    [TestCase("LLL-NNNN", "abc1", "ABC-1")]
    [TestCase("NN/NN/NNNN", "21122026", "21/12/2026")]
    [TestCase("NN/NN/NNNN", "2", "2")]
    public void Format_Cases(string pattern, string input, string expected)
    {
        Assert.That(new PatternStringConverter(pattern).Format(input), Is.EqualTo(expected));
    }

    [Test]
    public void Format_PatternStartingWithALiteral_ShowsItOnceThereIsInput()
    {
        var converter = new PatternStringConverter("#NNN");

        Assert.That(converter.Format("1"), Is.EqualTo("#1"));
        Assert.That(converter.Format("123"), Is.EqualTo("#123"));
    }

    [Test]
    public void Format_StopsAtTheLastInput_SoTrailingLiteralsNeverShow()
    {
        // A mask for typing: the literal after the last character would get in the way of backspace.
        var converter = new PatternStringConverter("NN%");

        Assert.That(converter.Format("1"), Is.EqualTo("1"));
        Assert.That(converter.Format("12"), Is.EqualTo("12"));
        Assert.That(new PatternStringConverter("(NN) NNNNN-NNNN").Format("11"), Is.EqualTo("(11"));
    }

    [Test]
    public void Letters_IncludeAccentedOnes()
    {
        Assert.That(new PatternStringConverter("LLL").Format("çãé"), Is.EqualTo("ÇÃÉ"));
    }

    [Test]
    public void Numeric_SkipsWhatIsNotADigit()
    {
        Assert.That(new PatternStringConverter("NN").Format("1x2"), Is.EqualTo("12"));
        Assert.That(new PatternStringConverter("NN").Format("½3"), Is.EqualTo("3"));
    }

    [Test]
    public void UpperCasing_IsInvariant()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            Assert.That(new PatternStringConverter("L").Format("i"), Is.EqualTo("I"));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Test]
    public void LiteralOnlyPattern_GivesNull()
    {
        var converter = new PatternStringConverter("---");

        Assert.That(converter.Format("123"), Is.Null);
        Assert.That(converter.ConvertBack("123"), Is.Null);
    }

    [Test]
    public void ConvertBack_DropsLiterals_AndExtraInput()
    {
        var converter = new PatternStringConverter("NNN.NNN.NNN-NN");

        Assert.That(converter.ConvertBack("123.456.789-00"), Is.EqualTo("12345678900"));
        Assert.That(converter.ConvertBack("123.456.789-0099"), Is.EqualTo("12345678900"));
    }

    [TestCase(null)]
    [TestCase("")]
    public void ConvertBack_Empty_PassesThrough(string? input)
    {
        Assert.That(new PatternStringConverter("NNN").ConvertBack(input), Is.EqualTo(input));
    }

    [Test]
    public void ConvertBack_NothingValid_IsNull()
    {
        Assert.That(new PatternStringConverter("NNN").ConvertBack("abc"), Is.Null);
    }

    [Test]
    public void FormatThenConvertBack_RoundTrips()
    {
        var converter = new PatternStringConverter("AA.AAA.AAA/AAAA-NN");

        foreach (var raw in new[] { "12345678000190", "12ABC34501DE35", "1", "12ABC" })
            Assert.That(converter.ConvertBack(converter.Format(raw)), Is.EqualTo(raw), raw);
    }

    [Test]
    public void Format_IsIdempotent()
    {
        var converter = new PatternStringConverter("(NN) NNNNN-NNNN");
        var once = converter.Format("11999998888");

        Assert.That(converter.Format(once), Is.EqualTo(once));
    }

    [Test]
    public void KeepCase_KeepsMixedCase()
    {
        Assert.That(new PatternStringConverter("AAAA", toUpperCase: false).Format("aB1c"), Is.EqualTo("aB1c"));
        Assert.That(new PatternStringConverter("AAAA", toUpperCase: false).ConvertBack("aB1c"), Is.EqualTo("aB1c"));
    }
}

[TestFixture]
public class DocumentConverterEdgeCaseTests
{
    [TestCase(null)]
    [TestCase("")]
    public void Brazil_FormatPhone_Empty_IsNull(string? input)
    {
        Assert.That(BrazilianDocumentConverters.FormatPhone(input), Is.Null);
    }

    [TestCase("(11) 3333-4444", "(11) 3333-4444")]
    [TestCase("11 9 9999 8888", "(11) 99999-8888")]
    [TestCase("119999", "(11) 9999")]
    public void Brazil_FormatPhone_NormalizesInput(string input, string expected)
    {
        Assert.That(BrazilianDocumentConverters.FormatPhone(input), Is.EqualTo(expected));
    }

    [TestCase("123", "123")]
    [TestCase("1234567890", "123.456.789-0")]
    [TestCase("123456789012", "12.345.678/9012")]
    [TestCase("12.345.678/0001-90", "12.345.678/0001-90")]
    [TestCase("abc", null)]
    public void Brazil_FormatCpfOrCnpj_PartialInput(string input, string? expected)
    {
        Assert.That(BrazilianDocumentConverters.FormatCpfOrCnpj(input), Is.EqualTo(expected));
    }

    [Test]
    public void Brazil_Cpf_IgnoresLetters()
    {
        Assert.That(BrazilianDocumentConverters.FormatCpf("12a345678900"), Is.EqualTo("123.456.789-00"));
    }

    [Test]
    public void Brazil_Cep_IgnoresExtraDigits()
    {
        Assert.That(BrazilianDocumentConverters.FormatCep("01310-100999"), Is.EqualTo("01310-100"));
    }

    [Test]
    public void Brazil_Cnpj_LowerCaseLettersAreUpperCased()
    {
        Assert.That(BrazilianDocumentConverters.Cnpj.ConvertBack("12.abc.345/01de-35"), Is.EqualTo("12ABC34501DE35"));
    }

    [Test]
    public void Converters_AreNewInstances()
    {
        // Each call builds a converter, so a page cannot change one another page uses.
        var first = BrazilianDocumentConverters.Cpf;
        var second = BrazilianDocumentConverters.Cpf;

        Assert.That(second, Is.Not.SameAs(first));
    }

    [Test]
    public void UnitedStates_PhoneAliases_FormatAlike()
    {
        Assert.That(USDocumentConverters.MobilePhone.Format("5551234567"), Is.EqualTo(USDocumentConverters.Phone.Format("5551234567")));
        Assert.That(USDocumentConverters.LandlinePhone.Format("5551234567"), Is.EqualTo(USDocumentConverters.Phone.Format("5551234567")));
    }

    [TestCase("+1 (555) 123-4567", "(155) 512-3456")]
    [TestCase("555.123.4567", "(555) 123-4567")]
    public void UnitedStates_FormatPhone_TakesDigitsInOrder(string input, string expected)
    {
        Assert.That(USDocumentConverters.FormatPhone(input), Is.EqualTo(expected));
    }

    [Test]
    public void UnitedStates_SsnAndZip_FromFormattedInput()
    {
        Assert.That(USDocumentConverters.FormatSsn("123-45-6789"), Is.EqualTo("123-45-6789"));
        Assert.That(USDocumentConverters.FormatZipCode("90210-1234"), Is.EqualTo("90210"));
        Assert.That(USDocumentConverters.FormatZipCodePlus4("90210"), Is.EqualTo("90210"));
        Assert.That(USDocumentConverters.FormatZipCodePlus4("902101"), Is.EqualTo("90210-1"));
    }

    [TestCase(null, null)]
    [TestCase("", "")]
    [TestCase("abc", null)]
    [TestCase("123", "123")]
    public void UnitedStates_EmptyInvalidOrPartial(string? input, string? expected)
    {
        Assert.That(USDocumentConverters.FormatSsn(input), Is.EqualTo(expected));
    }

    [TestCase("ABC-1D23", "ABC-1D23")]
    [TestCase("abc 1 d 2 3", "ABC-1D23")]
    [TestCase("AB", "AB")]
    [TestCase("ABCD", "ABC")]
    [TestCase("ABC1DD3", "ABC-1D3")]
    public void Mercosul_LicensePlate(string input, string expected)
    {
        Assert.That(MercosulDocumentConverters.FormatLicensePlate(input), Is.EqualTo(expected));
    }

    [Test]
    public void Mercosul_LicensePlate_ConvertBack_StoresWithoutDash()
    {
        Assert.That(MercosulDocumentConverters.LicensePlate.ConvertBack("ABC-1D23"), Is.EqualTo("ABC1D23"));
    }
}

[TestFixture]
public class VinEdgeCaseTests
{
    [Test]
    public void FormatVin_KeepsLengthAndOrder_OfValidCharacters()
    {
        Assert.That(VinConverter.FormatVin("wvwzzz1jzxw000001"), Is.EqualTo("WVWZZZ1JZXW000001"));
    }

    [Test]
    public void FormatVin_RemovesEveryIOQ_AnywhereInTheValue()
    {
        Assert.That(VinConverter.FormatVin("iAoBqC"), Is.EqualTo("ABC"));
    }

    [Test]
    public void FormatVin_DoesNotFilterOtherCharacters()
    {
        Assert.That(VinConverter.FormatVin("ab-1 2"), Is.EqualTo("AB-1 2"));
    }

    [Test]
    public void KeyboardValidator_StartsUnblocked()
    {
        Assert.That(new VinKeyboardValidator().IsKeyBlocked, Is.False);
    }

    [TestCase("Q")]
    [TestCase("O")]
    [TestCase("i")]
    public void KeyboardValidator_StaysBlocked_ForConsecutiveInvalidKeys(string key)
    {
        var validator = new VinKeyboardValidator();

        validator.OnKeyDown(new KeyboardEventArgs { Key = "I" });
        validator.OnKeyDown(new KeyboardEventArgs { Key = key });

        Assert.That(validator.IsKeyBlocked, Is.True);
    }

    [TestCase("Enter")]
    [TestCase("Tab")]
    [TestCase("ArrowLeft")]
    [TestCase("")]
    [TestCase("II")]
    public void KeyboardValidator_AllowsNavigationKeys(string key)
    {
        Assert.That(VinKeyboardValidator.IsValidVinKey(key), Is.True);
    }
}

[TestFixture]
public class MudFormValidatorEdgeCaseTests
{
    private sealed class Address
    {
        public string? Street { get; set; }
        public int Number { get; set; }
    }

    private sealed class AddressValidator : MudFormValidatorBase<Address>
    {
        public AddressValidator()
        {
            RuleFor(x => x.Street).NotEmpty().WithMessage("Street is required");
            RuleFor(x => x.Number).GreaterThan(0).WithMessage("Number must be positive")
                                  .LessThan(100000).WithMessage("Number is too large");
        }
    }

    [Test]
    public async Task UnknownProperty_HasNoErrors()
    {
        var errors = await new AddressValidator().ValidatePropertyAsync(new Address(), "Nope");

        Assert.That(errors, Is.Empty);
    }

    [Test]
    public async Task ValueProperty_IsValidated()
    {
        var errors = await new AddressValidator().ValidatePropertyAsync(new Address { Number = -1 }, nameof(Address.Number));

        Assert.That(errors, Is.EqualTo(new[] { "Number must be positive" }));
    }

    [Test]
    public async Task OtherPropertiesErrors_AreNotReported()
    {
        var errors = await new AddressValidator().ValidatePropertyAsync(new Address { Street = null, Number = 5 }, nameof(Address.Number));

        Assert.That(errors, Is.Empty);
    }

    [Test]
    public void WrongModelType_Throws()
    {
        Assert.That(async () => await new AddressValidator().ValidatePropertyAsync("not an address", nameof(Address.Street)),
            Throws.InstanceOf<InvalidCastException>());
    }

    [Test]
    public async Task Delegate_IsReusable()
    {
        var validate = new AddressValidator().ValidatePropertyAsync;

        Assert.That(await validate(new Address(), nameof(Address.Street)), Is.Not.Empty);
        Assert.That(await validate(new Address { Street = "Main" }, nameof(Address.Street)), Is.Empty);
    }

    [Test]
    public async Task FullValidation_StillWorks()
    {
        var result = await new AddressValidator().ValidateAsync(new Address());

        Assert.That(result.Errors.Select(e => e.PropertyName), Is.EquivalentTo(new[] { "Street", "Number" }));
    }
}

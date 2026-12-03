using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Mocklab.Host.Services;
using Scriban.Runtime;

namespace Mocklab.Tests.Unit;

/// <summary>
/// Helper functions are registered by reflection (PascalCase → snake_case). This pins the documented names so a
/// rename in ScribanTemplateHelpers cannot silently break templates in the wild.
/// </summary>
public class TemplateFunctionRegistryTests
{
    private static readonly string[] DocumentedTopLevelFunctions =
    [
        "guid", "random_int", "random_float", "random_double", "random_name", "random_first_name", "random_last_name",
        "random_email", "random_phone", "random_alpha_numeric", "random_string", "timestamp", "iso_timestamp", "now",
        "now_fmt", "date_format", "random_bool", "upper", "lower", "random_number_string", "random_company_name",
        "random_city", "random_country", "random_currency_code", "random_product_name", "random_job_title",
        "random_address", "random_iban", "random_username", "random_password", "random_age", "random_birthdate",
        "random_zip_code", "random_latitude", "random_longitude", "random_account_number", "random_swift_code",
        "random_credit_card_number", "random_price", "random_stock_symbol", "random_transaction_type", "random_ip",
        "random_mac_address", "random_url", "random_status", "random_http_status_code", "random_color",
        "random_hex_color", "random_department", "random_category", "random_role", "random_priority",
        "random_ticket_status", "random_order_status", "random_language_code", "random_continent", "random_timezone",
        "random_file_extension", "random_mime_type", "add", "subtract", "multiply", "divide", "date_time_add",
        "date_time_add_fmt", "faker", "body"
    ];

    private static readonly string[] DocumentedHelperFunctions =
    [
        "guid", "rand_int", "alphanum", "username", "email", "random_int", "random_name", "random_email", "upper", "faker"
    ];

    [Fact]
    public void Every_documented_function_is_registered()
    {
        var globals = new ScriptObject();
        ScribanTemplateProcessor.RegisterFunctions(globals, null);
        var helpers = (ScriptObject)globals["helpers"];

        var missingTopLevel = DocumentedTopLevelFunctions.Where(name => !globals.ContainsKey(name)).ToList();
        var missingHelpers = DocumentedHelperFunctions.Where(name => !helpers.ContainsKey(name)).ToList();

        Assert.Empty(missingTopLevel);
        Assert.Empty(missingHelpers);
        Assert.False(globals.ContainsKey("body_field")); // request-bound; exposed only as body('field')
    }

    [Theory]
    [InlineData("{{ random_int 5 5 }}", "5")]
    [InlineData("{{ random_int(7, 7) }}", "7")]
    [InlineData("{{ random_string 4 'a' }}", "aaaa")]
    [InlineData("{{ faker 'number.int' 3 3 }}", "3")]
    [InlineData("{{ helpers.random_int 2 2 }}", "2")]
    [InlineData("{{ helpers.rand_int(9, 9) }}", "9")]
    [InlineData("{{ add 1 2 }}", "3")]
    [InlineData("{{ upper 'x' }}", "X")]
    public void Functions_with_arguments_and_optional_parameters_render(string template, string expected)
    {
        var sut = new ScribanTemplateProcessor(NullLogger<ScribanTemplateProcessor>.Instance);

        Assert.Equal(expected, sut.ProcessTemplate(template, new DefaultHttpContext().Request));
    }

    [Fact]
    public void Zero_argument_forms_still_work()
    {
        var sut = new ScribanTemplateProcessor(NullLogger<ScribanTemplateProcessor>.Instance);
        var request = new DefaultHttpContext().Request;

        Assert.True(int.TryParse(sut.ProcessTemplate("{{ random_int }}", request), out var n) && n >= 1);
        Assert.True(Guid.TryParse(sut.ProcessTemplate("{{ guid }}", request), out _));
        Assert.Equal(4, sut.ProcessTemplate("{{ now_fmt 'yyyy' }}", request).Length);
        Assert.Equal(6, sut.ProcessTemplate("{{ random_alpha_numeric 6 }}", request).Length);
    }
}

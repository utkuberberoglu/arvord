using App.Application.Texts;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// ASP.NET's own refusals of a value that does not bind (FluentValidationFilter answers them in the envelope), said in the
    /// company's language (2026-12-06): each sentence is asked for while the request runs, after Text.Language is set. The English
    /// is ASP.NET's own.
    /// </summary>
    public static class BindingMessages
    {
        public static void Use(DefaultModelBindingMessageProvider messages)
        {
            messages.SetAttemptedValueIsInvalidAccessor((value, name) => Text.Of("api.valueNotValidFor", new { value, name }));
            messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => Text.Of("api.valueNotValid", new { value }));
            messages.SetUnknownValueIsInvalidAccessor(name => Text.Of("api.unknownValueFor", new { name }));
            messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => Text.Of("api.unknownValue"));
            messages.SetValueIsInvalidAccessor(value => Text.Of("api.valueInvalid", new { value }));
            messages.SetValueMustNotBeNullAccessor(value => Text.Of("api.valueInvalid", new { value }));
            messages.SetValueMustBeANumberAccessor(name => Text.Of("api.mustBeNumberFor", new { name }));
            messages.SetNonPropertyValueMustBeANumberAccessor(() => Text.Of("api.mustBeNumber"));
            messages.SetMissingBindRequiredValueAccessor(name => Text.Of("api.valueMissingFor", new { name }));
            messages.SetMissingKeyOrValueAccessor(() => Text.Of("api.valueMissing"));
            messages.SetMissingRequestBodyRequiredValueAccessor(() => Text.Of("api.bodyMissing"));
        }
    }
}

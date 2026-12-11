using App.Application.Texts;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace App.Application.Features.Processes
{
    /// <summary>
    /// Every call into process code (App.Processes) goes through here: the engine's conditions and
    /// action handlers, and the page hooks. A thrown exception or a missing answer becomes a
    /// message for the user and a log line with the process and the element's GUID; it never escapes
    /// (README decision 8: a broken process affects only itself).
    /// </summary>
    public static class ProcessCodeGuard
    {
        /// <summary>
        /// Calls method(request) on the process instance. Failure is null when it went well; Answer is
        /// the method's return value (null for void methods).
        /// </summary>
        public static (object? Answer, string? Failure) Invoke(CompiledProcess code, MethodInfo method, object request, Guid? elementId, ILogger logger)
        {
            object? answer;
            try
            {
                answer = method.Invoke(code.Instance, [request]);
            }
            catch (Exception exception)
            {
                var inner = exception is TargetInvocationException { InnerException: { } cause } ? cause : exception;
                logger.LogError(inner, "Process code {Class}.{Method} failed (process {Template}, element {Element})",
                    code.ClassName, method.Name, code.TemplateId, elementId);
                return (null, Text.Of("processes.codeFailed", new { method = $"{code.ClassName}.{method.Name}" }));
            }
            if (answer is null && method.ReturnType != typeof(void) && !MayReturnNull(method))
                return (null, Text.Of("processes.codeGaveNoAnswer", new { method = $"{code.ClassName}.{method.Name}" }));
            return (answer, null);
        }

        // A method declared to return "maybe nothing" (string?, int?, a [FieldDefault] with no value for
        // this request) answers with null on purpose; only a method that must answer fails without one.
        private static bool MayReturnNull(MethodInfo method) =>
            Nullable.GetUnderlyingType(method.ReturnType) is not null
            || (!method.ReturnType.IsValueType && new NullabilityInfoContext().Create(method.ReturnParameter).ReadState == NullabilityState.Nullable);
    }
}

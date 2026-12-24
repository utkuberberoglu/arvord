using App.Application.Texts;
using FluentValidation;

namespace App.Application.Features.Organization
{
    // Drag and drop changes.

    /// <summary>Null removes the user from any position.</summary>
    public record MoveUserRequest(Guid? PositionId);

    /// <summary>Null makes the position top level.</summary>
    public record SetPositionManagerRequest(Guid? ManagerPositionId);

    public record SetPositionDepartmentRequest(Guid DepartmentId);


    // Create / update forms. Strings are nullable so the validators below (with messages shown to
    // the user) own the "required" rule instead of MVC's implicit English one.

    public record SaveDepartmentRequest(string? Name, Guid? ParentDepartmentId, Guid? ManagerUserId);

    public record SavePositionRequest(string? Name, Guid? DepartmentId, Guid? ManagerPositionId);

    public record SaveUserRequest(string? FirstName, string? LastName, string? Email, Guid? PositionId);

    // Validation messages are user-facing: plain English, one sentence.

    public class SaveDepartmentRequestValidator : AbstractValidator<SaveDepartmentRequest>
    {
        public SaveDepartmentRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage(_ => Text.Of("organization.departmentNameRequired"))
                .MaximumLength(200).WithMessage(_ => Text.Of("organization.departmentNameTooLong"));
        }
    }

    public class SavePositionRequestValidator : AbstractValidator<SavePositionRequest>
    {
        public SavePositionRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage(_ => Text.Of("organization.positionNameRequired"))
                .MaximumLength(200).WithMessage(_ => Text.Of("organization.positionNameTooLong"));
        }
    }

    public class SaveUserRequestValidator : AbstractValidator<SaveUserRequest>
    {
        public SaveUserRequestValidator()
        {
            RuleFor(x => x.FirstName).NotEmpty().WithMessage(_ => Text.Of("organization.firstNameRequired"))
                .MaximumLength(100).WithMessage(_ => Text.Of("organization.firstNameTooLong"));
            RuleFor(x => x.LastName).NotEmpty().WithMessage(_ => Text.Of("organization.lastNameRequired"))
                .MaximumLength(100).WithMessage(_ => Text.Of("organization.lastNameTooLong"));
            RuleFor(x => x.Email).NotEmpty().WithMessage(_ => Text.Of("organization.emailRequired"))
                .MaximumLength(256).WithMessage(_ => Text.Of("organization.emailTooLong"))
                .EmailAddress().WithMessage(_ => Text.Of("organization.emailInvalid"));
        }
    }
}

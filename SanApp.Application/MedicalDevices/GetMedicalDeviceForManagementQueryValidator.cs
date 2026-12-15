using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceForManagementQueryValidator
    : AbstractValidator<GetMedicalDeviceForManagementQuery>
{
    public GetMedicalDeviceForManagementQueryValidator() => RuleFor(query => query.Id).NotEmpty();
}
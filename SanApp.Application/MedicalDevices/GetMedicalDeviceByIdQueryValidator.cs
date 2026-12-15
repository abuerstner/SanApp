using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceByIdQueryValidator : AbstractValidator<GetMedicalDeviceByIdQuery>
{
    public GetMedicalDeviceByIdQueryValidator() => RuleFor(query => query.Id).NotEmpty();
}
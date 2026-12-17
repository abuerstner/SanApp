using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Vehicles;
using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Tests.Vehicles;

public sealed class VehicleTypeManagementTests
{
    private static readonly Guid VehicleTypeId = Guid.Parse("e8e95768-4f20-4b9d-9c46-0cb3c1108598");

    [Fact]
    public async Task Update_requires_and_stores_a_valid_default_image()
    {
        var vehicleType = CreateVehicleType();
        var imageData = new byte[] { 0xff, 0xd8, 0xff };
        var handler = new UpdateVehicleTypeCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesConfigure).Object,
            CreateRepository(vehicleType).Object,
            CreateUnitOfWork().Object);

        var result = await handler.Handle(
            new UpdateVehicleTypeCommand(VehicleTypeId, "RTW", true, imageData, "image/jpeg"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(imageData, vehicleType.ImageData);
        Assert.Equal("image/jpeg", vehicleType.ImageContentType);
        Assert.Equal($"/vehicle-type-images/{VehicleTypeId:D}", result.Value!.ImagePath);
    }

    [Fact]
    public async Task Update_rejects_a_missing_default_image()
    {
        var vehicleType = CreateVehicleType();
        var handler = new UpdateVehicleTypeCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesConfigure).Object,
            CreateRepository(vehicleType).Object,
            CreateUnitOfWork().Object);

        var result = await handler.Handle(
            new UpdateVehicleTypeCommand(VehicleTypeId, "RTW", true, null, null), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "Vehicles.InvalidTypeImage");
        Assert.Null(vehicleType.ImageData);
    }

    [Fact]
    public async Task Activate_preserves_the_default_image_without_an_upload()
    {
        var vehicleType = CreateVehicleType();
        var imageData = new byte[] { 0xff, 0xd8, 0xff };
        Assert.True(vehicleType.TrySetImage(imageData, "image/jpeg"));
        var handler = new ActivateVehicleTypeCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesConfigure).Object,
            CreateRepository(vehicleType).Object,
            CreateUnitOfWork().Object);

        var result = await handler.Handle(new ActivateVehicleTypeCommand(VehicleTypeId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.IsActive);
        Assert.Equal(imageData, vehicleType.ImageData);
    }

    [Fact]
    public async Task Get_vehicle_type_image_returns_stored_bytes_to_an_authorized_user()
    {
        var vehicleType = CreateVehicleType();
        var imageData = new byte[] { 0xff, 0xd8, 0xff };
        Assert.True(vehicleType.TrySetImage(imageData, "image/jpeg"));
        var handler = new GetVehicleTypeImageQueryHandler(
            CreateAuthorization(PermissionCatalog.VehiclesView).Object,
            CreateRepository(vehicleType).Object,
            CreateUnitOfWork().Object);

        var result = await handler.Handle(new GetVehicleTypeImageQuery(VehicleTypeId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(imageData, Assert.IsType<ImageFileResult>(result.Value).Content);
        Assert.Equal("image/jpeg", result.Value.ContentType);
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorization(string permission)
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((string requestedPermission, CancellationToken _) => Task.FromResult(
                requestedPermission == permission
                    ? OperationResult.Success()
                    : OperationResult.Failure(new ResultError("Forbidden", "Forbidden", ResultErrorType.Forbidden))));
        return authorization;
    }

    private static Mock<IRepository<VehicleType>> CreateRepository(VehicleType vehicleType)
    {
        var repository = new Mock<IRepository<VehicleType>>();
        repository.Setup(service => service.FirstOrDefaultAsync(
                It.IsAny<Specification<VehicleType>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Specification<VehicleType> specification, CancellationToken _) =>
                specification.GetType() == typeof(VehicleTypeByIdSpecification) ? vehicleType : null);
        return repository;
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }

    private static VehicleType CreateVehicleType()
    {
        Assert.True(VehicleType.TryCreate(new VehicleTypeId(VehicleTypeId), "RTW", out var vehicleType));
        return vehicleType!;
    }
}
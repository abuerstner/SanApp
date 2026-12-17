using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.Tests.MedicalDevices;

public sealed class MedicalDeviceCategoryManagementTests
{
    private static readonly Guid CategoryId = Guid.Parse("e8b3d89e-8b16-470e-a85d-3d953e6b3f1f");

    [Fact]
    public async Task Create_requires_configuration_permission_and_persists_a_unique_category()
    {
        var authorization = CreateAuthorization();
        var categories = new Mock<IRepository<MedicalDeviceCategory>>();
        categories.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceCategory>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((MedicalDeviceCategory?)null);
        categories.Setup(repository => repository.AddAsync(It.IsAny<MedicalDeviceCategory>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var handler = new CreateMedicalDeviceCategoryCommandHandler(
            authorization.Object, categories.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(new CreateMedicalDeviceCategoryCommand(" Defibrillator "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Defibrillator", result.Value!.Name);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesConfigure, It.IsAny<CancellationToken>()), Times.Once);
        categories.Verify(repository => repository.AddAsync(
            It.Is<MedicalDeviceCategory>(category => category.NormalizedName == "DEFIBRILLATOR"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_rejects_case_insensitive_duplicate_names()
    {
        var categories = new Mock<IRepository<MedicalDeviceCategory>>();
        categories.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceCategory>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateCategory("DEFIBRILLATOR"));
        var handler = new CreateMedicalDeviceCategoryCommandHandler(
            CreateAuthorization().Object, categories.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(new CreateMedicalDeviceCategoryCommand(" defibrillator "), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "MedicalDevices.CategoryAlreadyExists");
        categories.Verify(repository => repository.AddAsync(
            It.IsAny<MedicalDeviceCategory>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_can_deactivate_a_category_without_removing_its_identity()
    {
        var category = CreateCategory("Defibrillator");
        var imageData = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };
        var categories = new Mock<IRepository<MedicalDeviceCategory>>();
        categories.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceCategory>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Specification<MedicalDeviceCategory> specification, CancellationToken _) =>
                specification.GetType() == typeof(MedicalDeviceCategoryByIdSpecification)
                    ? category
                    : null);
        var handler = new UpdateMedicalDeviceCategoryCommandHandler(
            CreateAuthorization().Object, categories.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(new UpdateMedicalDeviceCategoryCommand(
            CategoryId, "Defibrillator", false, imageData, "image/png"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.IsActive);
        Assert.Equal(CategoryId, category.Id.Value);
        Assert.Equal(imageData, category.ImageData);
        Assert.Equal($"/medical-device-category-images/{CategoryId:D}", result.Value.ImagePath);
    }

    [Fact]
    public async Task Update_rejects_a_missing_default_image()
    {
        var category = CreateCategory("Defibrillator");
        var categories = new Mock<IRepository<MedicalDeviceCategory>>();
        categories.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceCategory>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(category);
        var handler = new UpdateMedicalDeviceCategoryCommandHandler(
            CreateAuthorization().Object, categories.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(
            new UpdateMedicalDeviceCategoryCommand(CategoryId, "Defibrillator", true, null, null), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "MedicalDevices.InvalidCategoryImage");
        Assert.Null(category.ImageData);
    }

    [Fact]
    public async Task Set_active_preserves_an_existing_category_image_without_an_upload()
    {
        var category = CreateCategory("Defibrillator");
        var imageData = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };
        Assert.True(category.TrySetImage(imageData, "image/png"));
        var categories = new Mock<IRepository<MedicalDeviceCategory>>();
        categories.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceCategory>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(category);
        var handler = new SetMedicalDeviceCategoryActiveCommandHandler(
            CreateAuthorization().Object, categories.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(
            new SetMedicalDeviceCategoryActiveCommand(CategoryId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.IsActive);
        Assert.Equal(imageData, category.ImageData);
    }

    [Fact]
    public async Task Get_category_image_returns_the_stored_bytes_to_an_authorized_user()
    {
        var category = CreateCategory("Defibrillator");
        var imageData = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };
        Assert.True(category.TrySetImage(imageData, "image/png"));
        var categories = new Mock<IRepository<MedicalDeviceCategory>>();
        categories.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceCategory>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(category);
        var handler = new GetMedicalDeviceCategoryImageQueryHandler(
            CreateAuthorization().Object, categories.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(new GetMedicalDeviceCategoryImageQuery(CategoryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(imageData, Assert.IsType<ImageFileResult>(result.Value).Content);
        Assert.Equal("image/png", result.Value.ContentType);
    }

    [Fact]
    public async Task Category_list_requires_configuration_permission_when_inactive_entries_are_requested()
    {
        var authorization = CreateAuthorization();
        var categories = new Mock<IRepository<MedicalDeviceCategory>>();
        categories.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<MedicalDeviceCategory>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([CreateCategory("Defibrillator"), CreateCategory("Pulsoximeter", isActive: false)]);
        var handler = new GetMedicalDeviceCategoriesQueryHandler(authorization.Object, categories.Object);

        var result = await handler.Handle(new GetMedicalDeviceCategoriesQuery(IncludeInactive: true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Categories.Count);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesConfigure, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorization()
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.MedicalDevicesConfigure, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.MedicalDevicesView, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError("Forbidden", "Forbidden", ResultErrorType.Forbidden)));
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.MedicalDevicesManage, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError("Forbidden", "Forbidden", ResultErrorType.Forbidden)));
        return authorization;
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }

    private static MedicalDeviceCategory CreateCategory(string name, bool isActive = true)
    {
        Assert.True(MedicalDeviceCategory.TryCreate(new MedicalDeviceCategoryId(CategoryId), name, out var category));
        if (!isActive)
        {
            Assert.True(category!.TryUpdate(name, false));
        }

        return category!;
    }
}
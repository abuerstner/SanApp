using System.ComponentModel.DataAnnotations;

namespace SanApp.Domain.MedicalDevices;

public enum DeviceStatus
{
    [Display(Name = "Betriebsbereit")]
    Operational,
    [Display(Name = "Bald fällig")]
    DueSoon,
    [Display(Name = "Überfällig")]
    Overdue,
    [Display(Name = "Defekt")]
    Defective,
    [Display(Name = "Ausgemustert")]
    Decommissioned
}
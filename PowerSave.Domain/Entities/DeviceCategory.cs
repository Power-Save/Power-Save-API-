using System;
using System.Collections.Generic;

namespace PowerSave.Domain.Entities;

public class DeviceCategory
{
    public Guid Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }

    public ICollection<Device> Devices { get; set; } = new List<Device>();
}

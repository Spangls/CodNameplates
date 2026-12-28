using System;

namespace CodNameplates
{
    /// <summary>
    /// Subset of BepInEx.ConfigurationManager attributes recognized via reflection.
    /// Avoids a hard runtime dependency on ConfigurationManager.dll.
    /// </summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? ShowRangeAsPercent;
        public Action<BepInEx.Configuration.ConfigEntryBase> CustomDrawer;
        public bool? Browsable;
        public string Category;
        public object DefaultValue;
        public bool? HideDefaultButton;
        public bool? HideSettingName;
        public string Description;
        public string DispName;
        public int? Order;
        public bool? ReadOnly;
        public bool? IsAdvanced;
    }
}

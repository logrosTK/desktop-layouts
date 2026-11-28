using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace DesktopLayouts
{
    public sealed class Layout
    {
        public string Name { get; set; }
        public DateTime SavedAt { get; set; }
        public string DisplaySignature { get; set; }
        public string DisplayKey { get; set; }
        public string[] MonitorNames { get; set; }
        public bool IsDefault { get; set; }
        public int DisplayCount { get; set; }
        public int SpacingX { get; set; }
        public int SpacingY { get; set; }
        public int? PreviewOriginX { get; set; }
        public int? PreviewOriginY { get; set; }
        public List<IconPosition> Icons { get; set; }

        internal Layout WithDefault(string displayKey, bool value)
        {
            var updated = (Layout)MemberwiseClone();
            updated.DisplayKey = displayKey;
            updated.IsDefault = value;
            return updated;
        }

        internal Layout WithName(string name)
        {
            var updated = (Layout)MemberwiseClone();
            updated.Name = name;
            return updated;
        }

        internal void CheckDisplay(string currentSignature)
        {
            if (DisplaySignature != currentSignature)
                throw new InvalidOperationException(
                    Localization.Text("当前显示器配置和保存时不同。请检查分辨率、缩放、主屏、屏幕排列和任务栏位置。也可以在当前配置下另存一份布局。", "The current display setup differs from this layout. Check resolution, scaling, the primary display, screen arrangement and taskbar location, or save a layout for the current setup."));
        }
    }

    public sealed class IconPosition
    {
        public string Identity { get; set; }
        public string DisplayName { get; set; }
        public byte[] PreviewImage { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }

    internal sealed class LayoutStore
    {
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(List<Layout>));
        private readonly string filePath;

        public LayoutStore(string filePath)
        {
            this.filePath = filePath;
        }

        public bool IsArchive(string path)
        {
            return string.Equals(Path.GetFullPath(filePath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
        }

        public static List<Layout> Merge(List<Layout> current, List<Layout> imported)
        {
            var merged = new List<Layout>(current);
            var names = new HashSet<string>(current.Select(layout => layout.Name), StringComparer.OrdinalIgnoreCase);
            var defaults = new HashSet<string>(current.Where(layout => layout.IsDefault).Select(layout => layout.DisplayKey), StringComparer.Ordinal);
            foreach (Layout layout in imported)
            {
                string name = layout.Name;
                for (int index = 2; !names.Add(name); index++)
                    name = layout.Name + " (" + index + ")";

                Layout copy = layout.WithName(name);
                if (copy.IsDefault && !defaults.Add(copy.DisplayKey))
                    copy.IsDefault = false;
                merged.Add(copy);
            }
            return merged;
        }

        public bool AutoRestoreEnabled
        {
            get { return File.Exists(filePath + ".auto-restore"); }
            set
            {
                if (value)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                    using (File.Create(filePath + ".auto-restore")) { }
                }
                else
                {
                    File.Delete(filePath + ".auto-restore");
                }
            }
        }

        public List<Layout> Read()
        {
            if (!File.Exists(filePath))
                return new List<Layout>();

            using (var reader = XmlReader.Create(filePath, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            }))
            {
                var layouts = (List<Layout>)Serializer.Deserialize(reader);
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var defaults = new HashSet<string>(StringComparer.Ordinal);
                foreach (Layout layout in layouts)
                {
                    if (layout == null || string.IsNullOrWhiteSpace(layout.Name) || !names.Add(layout.Name)
                        || layout.DisplayCount <= 0 || string.IsNullOrEmpty(layout.DisplaySignature)
                        || layout.IsDefault && (string.IsNullOrEmpty(layout.DisplayKey) || !defaults.Add(layout.DisplayKey))
                        || layout.Icons == null || layout.Icons.Any(icon => icon == null || string.IsNullOrEmpty(icon.Identity))
                        || layout.Icons.Select(icon => icon.Identity).Distinct(StringComparer.OrdinalIgnoreCase).Count() != layout.Icons.Count)
                        throw new InvalidDataException(Localization.Text("布局存档内容不完整。", "The layout archive contains incomplete or invalid data."));
                }
                return layouts;
            }
        }

        public void Save(List<Layout> layouts)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            string stagingPath = filePath + ".tmp";
            try
            {
                using (var writer = XmlWriter.Create(stagingPath, new XmlWriterSettings { Indent = true }))
                    Serializer.Serialize(writer, layouts);

                if (File.Exists(filePath))
                    File.Replace(stagingPath, filePath, filePath + ".bak");
                else
                    File.Move(stagingPath, filePath);
            }
            finally
            {
                if (File.Exists(stagingPath))
                    File.Delete(stagingPath);
            }
        }
    }
}

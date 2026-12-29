using System;
using System.IO;
using System.Xml;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class MakeIcon
{
    [STAThread]
    static void Main()
    {
        var doc = new XmlDocument();
        doc.Load(@"icons\veylisk.svg");
        var mark = Geometry.Parse(doc.DocumentElement.FirstChild.Attributes["d"].Value);
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        using (var w = new BinaryWriter(File.Create(@"icons\Veylisk.ico")))
        {
            w.Write((ushort)0);
            w.Write((ushort)1);
            w.Write((ushort)sizes.Length);
            int pos = 6 + 16 * sizes.Length;
            foreach (int n in sizes)
            {
                var v = new DrawingVisual();
                using (var dc = v.RenderOpen())
                {
                    dc.PushTransform(new ScaleTransform(n / 24.0, n / 24.0));
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(34, 37, 42)), null,
                                            new Rect(0, 0, 24, 24), 4, 4);
                    dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(248, 250, 252)), null, mark);
                    dc.Pop();
                }
                var bm = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32);
                bm.Render(v);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bm));
                var stream = new MemoryStream();
                enc.Save(stream);
                var data = stream.ToArray();
                if (n == 256)
                    File.WriteAllBytes(@"icons\Veylisk.png", data);
                w.Write((byte)n);
                w.Write((byte)n);
                w.Write((ushort)0);
                w.Write((ushort)1);
                w.Write((ushort)32);
                w.Write(data.Length);
                w.Write(pos);
                long next = w.BaseStream.Position;
                w.BaseStream.Position = pos;
                w.Write(data);
                pos += data.Length;
                w.BaseStream.Position = next;
            }
        }
    }
}

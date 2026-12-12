using QRCoder;

namespace Mingle.API;

/// <summary>QR codes as SVG, dark on white so every phone camera reads them.</summary>
public static class QrCodes
{
    public static string Svg(string url)
    {
        using var qr = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.L);
        return new SvgQRCode(qr).GetGraphic(8, "#06212C", "#FFFFFF", drawQuietZones: true, sizingMode: SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}

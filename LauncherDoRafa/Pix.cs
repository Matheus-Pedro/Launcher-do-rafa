using System.Globalization;
using System.Text;

namespace LauncherDoRafa;

/// <summary>
/// O "Pix copia e cola" (BR Code do Banco Central, EMV) para a caixinha de Natal: a chave Pix, o valor escolhido e o
/// nome e a cidade de quem recebe (o padrão exige; aparecem só no app do banco, na hora de confirmar). Feito aqui
/// mesmo, sem API e sem nenhum segredo: é o mesmo QR que o app do banco gera para "receber um valor".
/// </summary>
public static class Pix
{
    private static string Field(string id, string value) => id + value.Length.ToString("00") + value;

    /// <summary>Sem acento e só o que o padrão aceita (A-Z, 0-9, espaço), no tamanho máximo do campo.</summary>
    private static string Clean(string s, int max)
    {
        var plain = new string(s.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        plain = new string(plain.Where(c => char.IsAsciiLetterOrDigit(c) || c == ' ').ToArray()).Trim().ToUpperInvariant();
        return plain.Length > max ? plain[..max] : plain;
    }

    public static string Payload(string key, string name, string city, decimal amount)
    {
        var account = Field("00", "br.gov.bcb.pix") + Field("01", key.Trim());
        var sb = new StringBuilder()
            .Append(Field("00", "01"))
            .Append(Field("26", account))
            .Append(Field("52", "0000"))
            .Append(Field("53", "986"));
        if (amount > 0) sb.Append(Field("54", amount.ToString("0.00", CultureInfo.InvariantCulture)));
        sb.Append(Field("58", "BR"))
          .Append(Field("59", Clean(name, 25) is { Length: > 0 } n ? n : "LAUNCHER DO RAFA"))
          .Append(Field("60", Clean(city, 15) is { Length: > 0 } c ? c : "SAO PAULO"))
          .Append(Field("62", Field("05", "***")))
          .Append("6304");
        var body = sb.ToString();
        return body + Crc16(body).ToString("X4");
    }

    /// <summary>CRC16-CCITT (polinômio 0x1021, começa em 0xFFFF), como o padrão pede.</summary>
    private static ushort Crc16(string s)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.UTF8.GetBytes(s))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++) crc = (ushort)((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1);
        }
        return crc;
    }
}

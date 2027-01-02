using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Hotel.Api.Services;

public class ExcelFile
{
    private const string SheetSpace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string OfficeSpace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageSpace = "http://schemas.openxmlformats.org/package/2006/relationships";

    private readonly List<(string Name, List<object?[]> Rows)> sheets = new List<(string Name, List<object?[]> Rows)>();

    public void AddSheet(string name, List<object?[]> rows)
    {
        sheets.Add((name, rows));
    }

    public byte[] Create()
    {
        StringBuilder types = new StringBuilder();
        StringBuilder list = new StringBuilder();
        StringBuilder links = new StringBuilder();
        for (int i = 1; i <= sheets.Count; i++)
        {
            types.Append($"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            list.Append($"<sheet name=\"{sheets[i - 1].Name}\" sheetId=\"{i}\" r:id=\"rId{i}\"/>");
            links.Append($"<Relationship Id=\"rId{i}\" Type=\"{OfficeSpace}/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>");
        }

        using MemoryStream stream = new MemoryStream();
        using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            AddPart(zip, "[Content_Types].xml", $"""
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>{types}</Types>
                """);
            AddPart(zip, "_rels/.rels", $"""
                <Relationships xmlns="{PackageSpace}"><Relationship Id="rId1" Type="{OfficeSpace}/officeDocument" Target="xl/workbook.xml"/></Relationships>
                """);
            AddPart(zip, "xl/workbook.xml", $"""
                <workbook xmlns="{SheetSpace}" xmlns:r="{OfficeSpace}"><sheets>{list}</sheets></workbook>
                """);
            AddPart(zip, "xl/_rels/workbook.xml.rels", $"""
                <Relationships xmlns="{PackageSpace}">{links}<Relationship Id="rIdStyle" Type="{OfficeSpace}/styles" Target="styles.xml"/></Relationships>
                """);
            AddPart(zip, "xl/styles.xml", $"""
                <styleSheet xmlns="{SheetSpace}"><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="3"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/><xf numFmtId="3" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>
                """);

            for (int i = 1; i <= sheets.Count; i++)
            {
                AddPart(zip, $"xl/worksheets/sheet{i}.xml", CreateSheet(sheets[i - 1].Rows));
            }
        }

        return stream.ToArray();
    }

    private static string CreateSheet(List<object?[]> rows)
    {
        StringBuilder text = new StringBuilder();
        text.Append($"<worksheet xmlns=\"{SheetSpace}\">");
        text.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" state=\"frozen\"/></sheetView></sheetViews>");
        text.Append("<cols><col min=\"1\" max=\"20\" width=\"22\" customWidth=\"1\"/></cols><sheetData>");

        for (int i = 0; i < rows.Count; i++)
        {
            text.Append("<row>");
            foreach (object? value in rows[i])
            {
                text.Append(CreateCell(value, i == 0));
            }

            text.Append("</row>");
        }

        text.Append("</sheetData></worksheet>");
        return text.ToString();
    }

    private static string CreateCell(object? value, bool isHeader)
    {
        if (value is decimal || value is int)
        {
            string number = Convert.ToString(value, CultureInfo.InvariantCulture)!;
            bool isWhole = Convert.ToDecimal(value) % 1 == 0;
            return isWhole ? $"<c s=\"2\"><v>{number}</v></c>" : $"<c><v>{number}</v></c>";
        }

        string content = value?.ToString() ?? "";
        string cleanContent = new string(content.Where(XmlConvert.IsXmlChar).ToArray());
        string safeContent = System.Security.SecurityElement.Escape(cleanContent);
        string style = isHeader ? " s=\"1\"" : "";
        return $"<c t=\"inlineStr\"{style}><is><t>{safeContent}</t></is></c>";
    }

    private static void AddPart(ZipArchive zip, string name, string content)
    {
        using StreamWriter writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n");
        writer.Write(content);
    }
}

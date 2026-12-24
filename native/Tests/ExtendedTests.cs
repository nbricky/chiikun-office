using CHiiKUN.Office.Core;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

internal static class ExtendedTests
{
    public static void Run(string fixtures, string output, Action<bool, string> assert)
    {
        RunLegacyTwentyRoundTrip(fixtures, output, assert);
        RunSaveSafetyTests(output, assert);
        RunSecurityAndMalformedTests(assert);
        RunDocxXlsxRegressionTests(assert);
        RunFormulaRegressionTests(assert);
        RunCsvRegressionTests(assert);
        Console.WriteLine("Extended native core tests completed; legacy round-trip directory " + Path.Combine(output, "legacy-roundtrip"));
    }

    static void RunLegacyTwentyRoundTrip(string fixtures, string output, Action<bool, string> assert)
    {
        string legacyOut = Path.Combine(output, "legacy-roundtrip");
        Directory.CreateDirectory(legacyOut);

        for (int i = 1; i <= 10; i++)
        {
            string id = i.ToString("00");

            // Legacy DOC: read -> edit -> save new DOCX -> reopen -> direct second save -> original SHA256 unchanged
            string srcDoc = Path.Combine(fixtures, "legacy", "doc-" + id + ".doc");
            var docBefore = DiskStamp.Read(srcDoc);
            byte[] docRaw = SafeFiles.Read(srcDoc);
            string docHashBefore = Convert.ToHexString(SHA256.HashData(docRaw));
            assert(docBefore.Digest == docHashBefore, "legacy DOC " + id + " initial SHA256");

            var docModel = Legacy.ReadDoc(docRaw, "旧DOC-" + id);
            assert(docModel.PlainText().Contains("CHIIKUN-DOC-" + id), "legacy DOC " + id + " read marker");

            string editMarker = "CHIIKUN-DOC-" + id + "-EDITED-中文✅";
            docModel.Header = "旧档迁移-" + id;
            docModel.Footer = "保留原件";
            docModel.PageNumbers = true;
            docModel.Blocks.Add(new DocBlock
            {
                Kind = "p",
                Runs = [new DocRun { Text = editMarker, Bold = true, Color = "123456" }]
            });

            string outDocx = Path.Combine(legacyOut, "doc-" + id + "-edited.docx");
            byte[] docxBytes = Docx.Write(docModel);
            var docxStamp = SafeFiles.Write(outDocx, docxBytes, confirmedOverwrite: true);
            using (var pkg = new SafePackage(SafeFiles.Read(outDocx)))
            {
                assert(pkg.Has("word/document.xml"), "legacy DOC " + id + " saved DOCX package valid");
                pkg.Xml("word/document.xml");
            }

            var reopenedDoc = Docx.Read(SafeFiles.Read(outDocx), "重开DOCX-" + id);
            string reopenedText = reopenedDoc.PlainText();
            assert(
                reopenedText.Contains("CHIIKUN-DOC-" + id)
                && reopenedText.Contains(editMarker)
                && reopenedDoc.Header == "旧档迁移-" + id
                && reopenedDoc.Footer == "保留原件"
                && reopenedDoc.PageNumbers,
                "legacy DOC " + id + " edited DOCX reopen check");

            string secondMarker = "SECOND-SAVE-DOC-" + id;
            reopenedDoc.Blocks.Add(new DocBlock { Kind = "p", Runs = [new DocRun { Text = secondMarker }] });
            docxStamp = SafeFiles.Write(outDocx, Docx.Write(reopenedDoc), expected: docxStamp);
            var reopenedDoc2 = Docx.Read(SafeFiles.Read(outDocx), "二次重开DOCX-" + id);
            string reopenedText2 = reopenedDoc2.PlainText();
            assert(
                reopenedText2.Contains("CHIIKUN-DOC-" + id)
                && reopenedText2.Contains(editMarker)
                && reopenedText2.Contains(secondMarker),
                "legacy DOC " + id + " direct second save reopen check");

            var docAfter = DiskStamp.Read(srcDoc);
            assert(
                docAfter.Digest == docBefore.Digest
                && docAfter.Length == docBefore.Length
                && File.ReadAllBytes(srcDoc).SequenceEqual(docRaw),
                "legacy DOC " + id + " original SHA256 unchanged");

            // Legacy XLS: read -> edit -> save new XLSX -> reopen -> direct second save -> original SHA256 unchanged
            string srcXls = Path.Combine(fixtures, "legacy", "sheet-" + id + ".xls");
            var xlsBefore = DiskStamp.Read(srcXls);
            byte[] xlsRaw = SafeFiles.Read(srcXls);
            string xlsHashBefore = Convert.ToHexString(SHA256.HashData(xlsRaw));
            assert(xlsBefore.Digest == xlsHashBefore, "legacy XLS " + id + " initial SHA256");

            var wb = Legacy.ReadXls(xlsRaw, "旧XLS-" + id);
            var calcBefore = new FormulaEngine(wb);
            assert(
                wb.Sheet.Get("A1") == "CHIIKUN-XLSX-" + id
                && Equals(calcBefore.Calculate("C2"), 3d * i),
                "legacy XLS " + id + " read marker and C2");

            string editCell = "CHIIKUN-XLS-" + id + "-EDITED-中文";
            wb.Sheet.Set("E1", editCell);
            wb.Sheet.Set("E2", "=C2+10");
            wb.Sheet.Styles["E2"] = new CellStyle { Bold = true, Format = "number", Fill = "DDEFE9" };

            string outXlsx = Path.Combine(legacyOut, "sheet-" + id + "-edited.xlsx");
            byte[] xlsxBytes = Xlsx.Write(wb);
            var xlsxStamp = SafeFiles.Write(outXlsx, xlsxBytes, confirmedOverwrite: true);
            using (var pkg = new SafePackage(SafeFiles.Read(outXlsx)))
            {
                assert(pkg.Has("xl/workbook.xml") && pkg.Has("xl/worksheets/sheet1.xml"), "legacy XLS " + id + " saved XLSX package valid");
                pkg.Xml("xl/workbook.xml");
                pkg.Xml("xl/worksheets/sheet1.xml");
            }

            var reopenedWb = Xlsx.Read(SafeFiles.Read(outXlsx), "重开XLSX-" + id);
            var calcAfter = new FormulaEngine(reopenedWb);
            assert(
                reopenedWb.Sheet.Get("A1") == "CHIIKUN-XLSX-" + id
                && reopenedWb.Sheet.Get("E1") == editCell
                && reopenedWb.Sheet.Get("E2") == "=C2+10"
                && reopenedWb.Sheet.Styles.TryGetValue("E2", out var e2Style)
                && e2Style.Bold
                && e2Style.Fill == "DDEFE9"
                && Equals(calcAfter.Calculate("C2"), 3d * i)
                && Equals(calcAfter.Calculate("E2"), 3d * i + 10d),
                "legacy XLS " + id + " edited XLSX reopen check");

            reopenedWb.Sheet.Set("E3", "=E2*2");
            xlsxStamp = SafeFiles.Write(outXlsx, Xlsx.Write(reopenedWb), expected: xlsxStamp);
            var reopenedWb2 = Xlsx.Read(SafeFiles.Read(outXlsx), "二次重开XLSX-" + id);
            var calcAfter2 = new FormulaEngine(reopenedWb2);
            assert(
                reopenedWb2.Sheet.Get("E3") == "=E2*2"
                && Equals(calcAfter2.Calculate("E3"), (3d * i + 10d) * 2d),
                "legacy XLS " + id + " direct second save reopen check");

            var xlsAfter = DiskStamp.Read(srcXls);
            assert(
                xlsAfter.Digest == xlsBefore.Digest
                && xlsAfter.Length == xlsBefore.Length
                && File.ReadAllBytes(srcXls).SequenceEqual(xlsRaw),
                "legacy XLS " + id + " original SHA256 unchanged");
        }
    }

    static void RunSaveSafetyTests(string output, Action<bool, string> assert)
    {
        string dir = Path.Combine(output, "safety-tests");
        Directory.CreateDirectory(dir);

        byte[] payloadA = Docx.Write(new DocumentModel { Name = "A", Blocks = [new DocBlock { Runs = [new DocRun { Text = "原件A" }] }] });
        byte[] payloadB = Docx.Write(new DocumentModel { Name = "B", Blocks = [new DocBlock { Runs = [new DocRun { Text = "新内容B" }] }] });

        string pathA = Path.Combine(dir, "keep-a.docx");
        string pathB = Path.Combine(dir, "other-b.docx");
        var stampA = SafeFiles.Write(pathA, payloadA, confirmedOverwrite: true);
        var stampB = SafeFiles.Write(pathB, payloadB, confirmedOverwrite: true);

        // Unconfirmed overwrite rejected
        bool rejectedOverwrite = false;
        try { SafeFiles.Write(pathA, payloadB, expected: null, confirmedOverwrite: false); }
        catch (IOException) { rejectedOverwrite = true; }
        assert(rejectedOverwrite && File.ReadAllBytes(pathA).SequenceEqual(payloadA), "未确认覆盖保护");

        // Cross-path stamp mismatch rejected
        bool rejectedCrossPath = false;
        try { SafeFiles.Write(pathB, payloadA, expected: stampA); }
        catch (IOException) { rejectedCrossPath = true; }
        assert(rejectedCrossPath && File.ReadAllBytes(pathB).SequenceEqual(payloadB), "跨路径 DiskStamp 保护");

        // External deletion detection
        File.Delete(pathB);
        assert(!stampB.Matches(), "外部删除后 DiskStamp.Matches 返回 false");
        bool rejectedDeleted = false;
        try { SafeFiles.Write(pathB, payloadB, expected: stampB); }
        catch (IOException) { rejectedDeleted = true; }
        assert(rejectedDeleted && !File.Exists(pathB), "外部删除后禁止静默回写");

        // Non-ASCII and spaces path
        string unicodePath = Path.Combine(dir, "中文 空格 路径.docx");
        var unicodeStamp = SafeFiles.Write(unicodePath, payloadA, confirmedOverwrite: true);
        unicodeStamp = SafeFiles.Write(unicodePath, payloadB, expected: unicodeStamp);
        assert(Docx.Read(SafeFiles.Read(unicodePath), "中文路径").PlainText().Contains("新内容B"), "非 ASCII 与空格路径保存重开");

        // No leftover temp files
        assert(Directory.GetFiles(dir, ".chiikun-*.tmp").Length == 0, "原子写入无残留临时文件");
    }

    static void RunSecurityAndMalformedTests(Action<bool, string> assert)
    {
        // XML DTD / XXE rejection
        using (var ms = new MemoryStream())
        {
            using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                using var s = z.CreateEntry("test.xml").Open();
                byte[] xxe = Encoding.UTF8.GetBytes("<!DOCTYPE a [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><a>&x;</a>");
                s.Write(xxe, 0, xxe.Length);
            }
            using var pkg = new SafePackage(ms.ToArray());
            bool rejectedXxe = false;
            try { pkg.Xml("test.xml"); }
            catch (XmlException) { rejectedXxe = true; }
            assert(rejectedXxe, "XML DTD/XXE 拒绝");
        }

        // Case-insensitive duplicate ZIP entry rejection
        using (var ms = new MemoryStream())
        {
            using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                using (var s1 = z.CreateEntry("word/document.xml").Open()) s1.WriteByte((byte)'<');
                using (var s2 = z.CreateEntry("WORD/document.xml").Open()) s2.WriteByte((byte)'<');
            }
            bool rejectedDup = false;
            try { using var bad = new SafePackage(ms.ToArray()); }
            catch (InvalidDataException) { rejectedDup = true; }
            assert(rejectedDup, "ZIP 大小写重复条目拒绝");
        }

        // Encrypted DOC flag rejected as InvalidDataException
        byte[] encDoc = new byte[4096];
        BinaryPrimitives.WriteUInt16LittleEndian(encDoc.AsSpan(0, 2), 0xA5EC);
        BinaryPrimitives.WriteUInt16LittleEndian(encDoc.AsSpan(2, 2), 0x00C1);
        BinaryPrimitives.WriteUInt16LittleEndian(encDoc.AsSpan(10, 2), 0x0100);
        bool rejectedEncDoc = false;
        try { Legacy.ReadDoc(BuildMinimalCfb("WordDocument", encDoc, "0Table"), "enc.doc"); }
        catch (InvalidDataException) { rejectedEncDoc = true; }
        assert(rejectedEncDoc, "加密 DOC 安全拒绝");

        // Malformed DOC FIB csw overflow rejected as InvalidDataException (not ArgumentOutOfRangeException)
        byte[] badFibDoc = new byte[4096];
        BinaryPrimitives.WriteUInt16LittleEndian(badFibDoc.AsSpan(0, 2), 0xA5EC);
        BinaryPrimitives.WriteUInt16LittleEndian(badFibDoc.AsSpan(2, 2), 0x00C1);
        BinaryPrimitives.WriteUInt16LittleEndian(badFibDoc.AsSpan(32, 2), 5000);
        bool rejectedBadFib = false;
        try { Legacy.ReadDoc(BuildMinimalCfb("WordDocument", badFibDoc, "0Table"), "badfib.doc"); }
        catch (InvalidDataException) { rejectedBadFib = true; }
        assert(rejectedBadFib, "损坏 DOC FIB 越界安全拒绝");

        // Encrypted XLS (FILEPASS 0x002F) rejected as InvalidDataException
        byte[] encXls = new byte[4096];
        BinaryPrimitives.WriteUInt16LittleEndian(encXls.AsSpan(0, 2), 0x0809);
        BinaryPrimitives.WriteUInt16LittleEndian(encXls.AsSpan(2, 2), 4);
        BinaryPrimitives.WriteUInt16LittleEndian(encXls.AsSpan(4, 2), 0x0600);
        BinaryPrimitives.WriteUInt16LittleEndian(encXls.AsSpan(8, 2), 0x002F);
        BinaryPrimitives.WriteUInt16LittleEndian(encXls.AsSpan(10, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(encXls.AsSpan(12, 2), 0x000A);
        bool rejectedEncXls = false;
        try { Legacy.ReadXls(BuildMinimalCfb("Workbook", encXls, null), "enc.xls"); }
        catch (InvalidDataException) { rejectedEncXls = true; }
        assert(rejectedEncXls, "加密 XLS FILEPASS 安全拒绝");

        // Invalid XLS BOUNDSHEET offset rejected as InvalidDataException
        byte[] badOffXls = new byte[4096];
        BinaryPrimitives.WriteUInt16LittleEndian(badOffXls.AsSpan(0, 2), 0x0809);
        BinaryPrimitives.WriteUInt16LittleEndian(badOffXls.AsSpan(2, 2), 4);
        BinaryPrimitives.WriteUInt16LittleEndian(badOffXls.AsSpan(4, 2), 0x0600);
        BinaryPrimitives.WriteUInt16LittleEndian(badOffXls.AsSpan(8, 2), 0x0085);
        BinaryPrimitives.WriteUInt16LittleEndian(badOffXls.AsSpan(10, 2), 10);
        BinaryPrimitives.WriteInt32LittleEndian(badOffXls.AsSpan(12, 4), 5000);
        badOffXls[18] = 2;
        badOffXls[19] = 0;
        badOffXls[20] = (byte)'S';
        badOffXls[21] = (byte)'1';
        BinaryPrimitives.WriteUInt16LittleEndian(badOffXls.AsSpan(22, 2), 0x000A);
        bool rejectedBadOff = false;
        try { Legacy.ReadXls(BuildMinimalCfb("Workbook", badOffXls, null), "badoff.xls"); }
        catch (InvalidDataException) { rejectedBadOff = true; }
        assert(rejectedBadOff, "异常 XLS BOUNDSHEET 偏移安全拒绝");
    }

    static byte[] BuildMinimalCfb(string streamName, byte[] payload4096, string? emptySecondStream)
    {
        if (payload4096.Length != 4096) throw new ArgumentException("payload must be 4096 bytes");
        byte[] cfb = new byte[512 * 11];
        byte[] sig = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
        sig.CopyTo(cfb, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(cfb.AsSpan(26, 2), 3);
        BinaryPrimitives.WriteUInt16LittleEndian(cfb.AsSpan(28, 2), 0xFFFE);
        BinaryPrimitives.WriteUInt16LittleEndian(cfb.AsSpan(30, 2), 9);
        BinaryPrimitives.WriteUInt16LittleEndian(cfb.AsSpan(32, 2), 6);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(44, 4), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(48, 4), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(56, 4), 4096);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(60, 4), 0xFFFFFFFE);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(64, 4), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(68, 4), 0xFFFFFFFE);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(72, 4), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(76, 4), 0);
        for (int i = 1; i < 109; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(76 + i * 4, 4), 0xFFFFFFFF);

        // Sector 0: FAT
        int fatOff = 512;
        for (int i = 0; i < 128; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(fatOff + i * 4, 4), 0xFFFFFFFF);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(fatOff + 0 * 4, 4), 0xFFFFFFFD);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(fatOff + 1 * 4, 4), 0xFFFFFFFE);
        for (uint s = 2; s < 9; s++)
            BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(fatOff + (int)s * 4, 4), s + 1);
        BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(fatOff + 9 * 4, 4), 0xFFFFFFFE);

        // Sector 1: Directory
        void WriteDirEntry(int slot, string name, byte type, uint start, uint size)
        {
            int off = 1024 + slot * 128;
            byte[] nm = Encoding.Unicode.GetBytes(name + "\0");
            nm.CopyTo(cfb, off);
            BinaryPrimitives.WriteUInt16LittleEndian(cfb.AsSpan(off + 64, 2), (ushort)nm.Length);
            cfb[off + 66] = type;
            BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(off + 116, 4), start);
            BinaryPrimitives.WriteUInt32LittleEndian(cfb.AsSpan(off + 120, 4), size);
        }
        WriteDirEntry(0, "Root Entry", 5, 0xFFFFFFFE, 0);
        WriteDirEntry(1, streamName, 2, 2, 4096);
        if (emptySecondStream != null)
            WriteDirEntry(2, emptySecondStream, 2, 0xFFFFFFFE, 0);

        // Sectors 2..9: payload
        payload4096.CopyTo(cfb, 1536);
        return cfb;
    }

    static void RunDocxXlsxRegressionTests(Action<bool, string> assert)
    {
        // DOCX: w:fill="auto" must not become dark background, false flags stay false, duplicate numId safe
        var rawFiles = new Dictionary<string, byte[]>
        {
            ["[Content_Types].xml"] = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>"),
            ["_rels/.rels"] = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>"),
            ["word/_rels/document.xml.rels"] = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"/>"),
            ["word/numbering.xml"] = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><w:numbering xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:abstractNum w:abstractNumId=\"1\"><w:lvl w:ilvl=\"0\"><w:numFmt w:val=\"bullet\"/></w:lvl></w:abstractNum><w:abstractNum w:abstractNumId=\"1\"><w:lvl w:ilvl=\"0\"><w:numFmt w:val=\"decimal\"/></w:lvl></w:abstractNum><w:num w:numId=\"1\"><w:abstractNumId w:val=\"1\"/></w:num><w:num w:numId=\"1\"><w:abstractNumId w:val=\"1\"/></w:num></w:numbering>"),
            ["word/document.xml"] = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:rPr><w:b w:val=\"0\"/><w:i w:val=\"false\"/><w:strike w:val=\"0\"/><w:u w:val=\"none\"/><w:shd w:val=\"clear\" w:fill=\"auto\"/></w:rPr><w:t>AutoFill</w:t></w:r></w:p></w:body></w:document>")
        };
        var parsedDoc = Docx.Read(SafePackage.Build(rawFiles), "edge.docx");
        var run0 = parsedDoc.Blocks[0].Runs[0];
        assert(!run0.Bold && !run0.Italic && !run0.Strike && !run0.Underline && run0.Background == "", "DOCX auto 底纹与 false 样式标记解析");

        // DOCX: illegal XML control chars sanitized cleanly on Write
        var dirtyDoc = new DocumentModel
        {
            Name = "ctrl",
            Header = "页眉\u0000\u0007测试",
            Blocks = [new DocBlock { Runs = [new DocRun { Text = "正文\u0000\u000B内容✅" }] }]
        };
        var cleanDoc = Docx.Read(Docx.Write(dirtyDoc), "clean");
        assert(cleanDoc.PlainText().Contains("正文内容✅") && cleanDoc.Header == "页眉测试", "DOCX 非法控制字符清理与有效 XML 输出");

        // XLSX: formula returning "#1 订单" writes t="str", while "=1/0" writes t="e"; illegal XML chars sanitized
        var wb = new Workbook { Name = "edge" };
        wb.Sheet.Set("A1", "=\"#1 订单\"");
        wb.Sheet.Set("A2", "=1/0");
        wb.Sheet.Set("A3", "控制\u0000字符");
        byte[] xlsxBytes = Xlsx.Write(wb);
        using (var pkg = new SafePackage(xlsxBytes))
        {
            var shXml = pkg.Xml("xl/worksheets/sheet1.xml").ToString();
            assert(shXml.Contains("t=\"str\"") && shXml.Contains("t=\"e\""), "XLSX #前缀字符串与真错误单元格类型区分");
        }
        var rw = Xlsx.Read(xlsxBytes, "edge-back");
        var calc = new FormulaEngine(rw);
        assert(Equals(calc.Calculate("A1"), "#1 订单") && Equals(calc.Calculate("A2"), "#DIV/0!") && rw.Sheet.Get("A3") == "控制字符", "XLSX 特殊字符串公式与控制字符往返");
    }

    static void RunFormulaRegressionTests(Action<bool, string> assert)
    {
        var wb = new Workbook { Name = "calc" };
        var s1 = wb.Sheet;
        s1.Name = "主表";
        var s2 = new Worksheet { Name = "表二" };
        wb.Sheets.Add(s2);

        s1.Set("A1", "3");
        s1.Set("A2", "4");
        s1.Set("B1", "标题");
        s1.Set("B3", "5");
        s1.Set("B4", "2");
        s1.Set("C1", "k"); s1.Set("D1", "10");
        s1.Set("C2", "m"); s1.Set("D2", "20");
        s1.Set("C3", "k"); s1.Set("D3", "30");
        s2.Set("A1", "77");
        s2.Set("B1", "='主表'!E12");

        s1.Set("E1", "=ROUNDUP(0.14,2)");
        s1.Set("E2", "=ROUNDDOWN(0.29,2)");
        s1.Set("E3", "=ROUNDDOWN(-1.29,1)");
        s1.Set("E4", "=PRODUCT(Z1:Z3)");
        s1.Set("E5", "=PRODUCT(A1:A2)");
        s1.Set("E6", "=COUNTIF(B1:B4,\">3\")");
        s1.Set("E7", "=COUNTIF(B1:B4,\"<10\")");
        s1.Set("E8", "=COUNTIF(B1:B4,\"<>5\")");
        s1.Set("E9", "=TEXT(1234.5,\"#,##0.00\")");
        s1.Set("E10", "=TEXT(12.6,\"0\")");
        s1.Set("E11", "=XLOOKUP(\"k\",C1:C3,D1:D3,\"none\",0,-1)");
        s1.Set("E12", "='表二'!B1");
        s1.Set("E13", "='表二'!A1+3");
        s1.Set("E14", "=IFERROR(#DIV/0!,99)");
        s1.Set("E15", "=#N/A");

        var calc = new FormulaEngine(wb);
        var cases = new (string addr, object expected)[]
        {
            ("E1", 0.14d),
            ("E2", 0.29d),
            ("E3", -1.2d),
            ("E4", 0d),
            ("E5", 12d),
            ("E6", 1d),
            ("E7", 2d),
            ("E8", 3d),
            ("E9", "1,234.50"),
            ("E10", "13"),
            ("E11", 30d),
            ("E12", "#CIRC!"),
            ("E13", 80d),
            ("E14", 99d),
            ("E15", "#N/A")
        };
        foreach (var (addr, expected) in cases)
        {
            var actual = calc.Calculate(addr);
            bool ok = expected is double ed && actual is double ad ? Math.Abs(ed - ad) < 1e-9 : Equals(expected, actual);
            assert(ok, "extended formula " + addr + " expected " + expected + " got " + actual);
        }

        // 1904 date system check
        var wb1904 = new Workbook { Name = "d1904", Date1904 = true };
        wb1904.Sheet.Set("A1", "=DATE(1904,1,1)");
        assert(Equals(new FormulaEngine(wb1904).Calculate("A1"), 0d), "1904 日期系统 DATE(1904,1,1)=0");
    }

    static void RunCsvRegressionTests(Action<bool, string> assert)
    {
        var wb = Csv.Read("\uFEFFa,b\r\n-12.5,=CMD\r\n-1+1,@SUM(1)", ',', "bom");
        assert(wb.Sheet.Get("A1") == "a" && wb.Sheet.Get("A2") == "-12.5", "CSV UTF-8 BOM 清理与负数读取");
        string csvText = Csv.Write(wb);
        assert(
            csvText.Contains("\"-12.5\"")
            && csvText.Contains("\"'=CMD\"")
            && csvText.Contains("\"'-1+1\"")
            && csvText.Contains("\"'@SUM(1)\""),
            "CSV 保留纯负数并转义注入公式");

        bool rejectedQuote = false;
        try { Csv.Read("\"unclosed", ',', "bad"); }
        catch (InvalidDataException) { rejectedQuote = true; }
        assert(rejectedQuote, "CSV 未闭合引号拒绝");

        string tooManyCols = string.Join(",", Enumerable.Range(0, 260).Select(x => "1"));
        bool rejectedCols = false;
        try { Csv.Read(tooManyCols, ',', "wide"); }
        catch (InvalidDataException) { rejectedCols = true; }
        assert(rejectedCols, "CSV 超出 256 列安全拒绝");
    }
}

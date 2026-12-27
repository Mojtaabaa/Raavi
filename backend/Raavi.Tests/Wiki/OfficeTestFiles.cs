using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using P = DocumentFormat.OpenXml.Presentation;
using Xdr = DocumentFormat.OpenXml.Drawing.Spreadsheet;

namespace Raavi.Tests.Wiki;

internal static class OfficeTestFiles
{
    internal static readonly byte[] TinyPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0,
    ];

    internal static byte[] Docx(string title, string paragraphText)
    {
        using var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
        {
            doc.PackageProperties.Title = title;
            var main = doc.AddMainDocumentPart();
            var docBody = new W.Body();
            foreach (var line in paragraphText.Split('\n'))
            {
                docBody.Append(new W.Paragraph(new W.Run(new W.Text(line))));
            }

            main.Document = new W.Document(docBody);
        }

        return ms.ToArray();
    }

    internal static byte[] DocxWithPng(string title, string paragraphText, byte[] pngBytes)
    {
        using var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
        {
            doc.PackageProperties.Title = title;
            var main = doc.AddMainDocumentPart();
            var docBody = new W.Body();
            docBody.Append(new W.Paragraph(new W.Run(new W.Text(paragraphText))));

            var imagePart = main.AddImagePart(ImagePartType.Png);
            using (var stream = imagePart.GetStream(FileMode.Create, FileAccess.Write))
            {
                stream.Write(pngBytes);
            }

            var relId = main.GetIdOfPart(imagePart);
            docBody.Append(new W.Paragraph(new W.Run(CreateInlineDrawing(relId))));
            main.Document = new W.Document(docBody);
        }

        return ms.ToArray();
    }

    internal static byte[] Xlsx(params (string CellRef, string Value)[] cells) =>
        XlsxSheets(("Data", cells));

    internal static byte[] XlsxSheets(params (string SheetName, (string CellRef, string Value)[] Cells)[] sheets)
    {
        using var ms = new MemoryStream();
        using (var doc = SpreadsheetDocument.Create(ms, SpreadsheetDocumentType.Workbook))
        {
            var wbPart = doc.AddWorkbookPart();
            wbPart.Workbook = new Workbook();
            var sheetList = new Sheets();
            uint sheetId = 1;
            foreach (var (sheetName, cells) in sheets)
            {
                var sheetPart = wbPart.AddNewPart<WorksheetPart>();
                var sheetData = new SheetData();
                foreach (var (cellRef, value) in cells)
                {
                    sheetData.Append(new Row(new Cell
                    {
                        CellReference = cellRef,
                        DataType = CellValues.InlineString,
                        InlineString = new InlineString(new Text(value)),
                    }));
                }

                sheetPart.Worksheet = new Worksheet(sheetData);
                sheetList.Append(new Sheet
                {
                    Name = sheetName.Length > 31 ? sheetName[..31] : sheetName,
                    SheetId = sheetId,
                    Id = wbPart.GetIdOfPart(sheetPart),
                });
                sheetId++;
            }

            wbPart.Workbook.AppendChild(sheetList);
        }

        return ms.ToArray();
    }

    internal static byte[] XlsxWithSheetImage(string sheetName, (string CellRef, string Value) cell, byte[] pngBytes) =>
        XlsxWithSheetImages((sheetName, [cell], pngBytes));

    internal static byte[] XlsxWithSheetImages(params (string SheetName, (string CellRef, string Value)[] Cells, byte[]? Png)[] sheets)
    {
        using var ms = new MemoryStream();
        using (var doc = SpreadsheetDocument.Create(ms, SpreadsheetDocumentType.Workbook))
        {
            var wbPart = doc.AddWorkbookPart();
            wbPart.Workbook = new Workbook();
            var sheetList = new Sheets();
            uint sheetId = 1;
            foreach (var (sheetName, cells, png) in sheets)
            {
                var wsPart = wbPart.AddNewPart<WorksheetPart>();
                var sheetData = new SheetData();
                foreach (var (cellRef, value) in cells)
                {
                    sheetData.Append(new Row(new Cell
                    {
                        CellReference = cellRef,
                        DataType = CellValues.InlineString,
                        InlineString = new InlineString(new Text(value)),
                    }));
                }

                if (png is { Length: > 0 })
                {
                    var drawingsPart = wsPart.AddNewPart<DrawingsPart>();
                    var imagePart = drawingsPart.AddImagePart(ImagePartType.Png);
                    using (var stream = imagePart.GetStream(FileMode.Create, FileAccess.Write))
                    {
                        stream.Write(png);
                    }

                    var embedId = drawingsPart.GetIdOfPart(imagePart);
                    drawingsPart.WorksheetDrawing = new Xdr.WorksheetDrawing(
                        new Xdr.TwoCellAnchor(
                            new Xdr.FromMarker(new Xdr.ColumnId("0"), new Xdr.ColumnOffset("0"), new Xdr.RowId("1"), new Xdr.RowOffset("0")),
                            new Xdr.ToMarker(new Xdr.ColumnId("3"), new Xdr.ColumnOffset("0"), new Xdr.RowId("5"), new Xdr.RowOffset("0")),
                            new Xdr.Picture(
                                new Xdr.NonVisualPictureProperties(
                                    new Xdr.NonVisualDrawingProperties { Id = 2U, Name = "chart.png" },
                                    new Xdr.NonVisualPictureDrawingProperties(new A.PictureLocks { NoChangeAspect = true })),
                                new Xdr.BlipFill(new A.Blip { Embed = embedId }, new A.Stretch(new A.FillRectangle())),
                                new Xdr.ShapeProperties(
                                    new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = 0, Cy = 0 }),
                                    new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })),
                            new Xdr.ClientData()));

                    wsPart.Worksheet = new Worksheet(sheetData, new DocumentFormat.OpenXml.Spreadsheet.Drawing { Id = wsPart.GetIdOfPart(drawingsPart) });
                }
                else
                {
                    wsPart.Worksheet = new Worksheet(sheetData);
                }

                sheetList.Append(new Sheet
                {
                    Name = sheetName.Length > 31 ? sheetName[..31] : sheetName,
                    SheetId = sheetId,
                    Id = wbPart.GetIdOfPart(wsPart),
                });
                sheetId++;
            }

            wbPart.Workbook.AppendChild(sheetList);
        }

        return ms.ToArray();
    }

    internal static byte[] PptxWithSlidePictures(byte[] pngA, byte[]? pngB = null, string caption = "Caption")
    {
        using var ms = new MemoryStream();
        using (var doc = PresentationDocument.Create(ms, PresentationDocumentType.Presentation))
        {
            var presPart = doc.AddPresentationPart();
            presPart.Presentation = new P.Presentation(
                new P.SlideIdList(),
                new P.SlideSize { Cx = 9144000, Cy = 6858000 },
                new P.NotesSize { Cx = 6858000, Cy = 9144000 },
                new P.DefaultTextStyle());

            var slidePart = presPart.AddNewPart<SlidePart>();
            var shapes = new List<OpenXmlElement>
            {
                new P.NonVisualGroupShapeProperties(
                    new P.NonVisualDrawingProperties { Id = 1U, Name = string.Empty },
                    new P.NonVisualGroupShapeDrawingProperties(),
                    new P.ApplicationNonVisualDrawingProperties()),
                new P.GroupShapeProperties(new A.TransformGroup()),
                CreatePresentationPicture(slidePart, pngA, 1U, 800_000L, 400_000L),
            };

            if (pngB is { Length: > 0 })
            {
                shapes.Add(CreatePresentationPicture(slidePart, pngB, 2U, 4_000_000L, 400_000L));
            }

            shapes.Add(CreatePresentationTextBox(caption, 3U));

            slidePart.Slide = new P.Slide(
                new P.CommonSlideData(new P.ShapeTree(shapes)) { Name = string.Empty },
                new P.ColorMapOverride(new A.MasterColorMapping()));

            presPart.Presentation.SlideIdList!.Append(new P.SlideId { Id = 256U, RelationshipId = presPart.GetIdOfPart(slidePart) });
        }

        return ms.ToArray();
    }

    private static P.Picture CreatePresentationPicture(SlidePart slidePart, byte[] pngBytes, uint shapeId, long offsetX, long offsetY)
    {
        var imagePart = slidePart.AddImagePart(ImagePartType.Png);
        using (var stream = imagePart.GetStream(FileMode.Create, FileAccess.Write))
        {
            stream.Write(pngBytes);
        }

        var relId = slidePart.GetIdOfPart(imagePart);
        const long cx = 2_500_000L;
        const long cy = 1_800_000L;
        return new P.Picture(
            new P.NonVisualPictureProperties(
                new P.NonVisualDrawingProperties { Id = shapeId, Name = $"picture{shapeId}.png" },
                new P.NonVisualPictureDrawingProperties(new A.PictureLocks { NoChangeAspect = true })),
            new P.BlipFill(new A.Blip { Embed = relId }, new A.Stretch(new A.FillRectangle())),
            new P.ShapeProperties(
                new A.Transform2D(new A.Offset { X = offsetX, Y = offsetY }, new A.Extents { Cx = cx, Cy = cy }),
                new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }));
    }

    private static P.Shape CreatePresentationTextBox(string text, uint shapeId) =>
        new(
            new P.NonVisualShapeProperties(
                new P.NonVisualDrawingProperties { Id = shapeId, Name = "Title" },
                new P.NonVisualShapeDrawingProperties(new A.ShapeLocks { NoGrouping = true }),
                new P.ApplicationNonVisualDrawingProperties(new P.PlaceholderShape())),
            new P.ShapeProperties(),
            new P.TextBody(
                new A.BodyProperties(),
                new A.ListStyle(),
                new A.Paragraph(new A.Run(new A.Text(text)))));

    private static W.Drawing CreateInlineDrawing(string relationshipId)
    {
        const long cx = 1_500_000L;
        const long cy = 1_000_000L;
        return new W.Drawing(
            new DW.Inline(
                new DW.Extent { Cx = cx, Cy = cy },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = 1U, Name = "preview.png" },
                new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(
                    new A.GraphicData(
                        new PIC.Picture(
                            new PIC.NonVisualPictureProperties(
                                new PIC.NonVisualDrawingProperties { Id = 0U, Name = "preview.png" },
                                new PIC.NonVisualPictureDrawingProperties()),
                            new PIC.BlipFill(
                                new A.Blip { Embed = relationshipId },
                                new A.Stretch(new A.FillRectangle())),
                            new PIC.ShapeProperties(
                                new A.Transform2D(
                                    new A.Offset { X = 0L, Y = 0L },
                                    new A.Extents { Cx = cx, Cy = cy }),
                                new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                    { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            {
                DistanceFromTop = 0U,
                DistanceFromBottom = 0U,
                DistanceFromLeft = 0U,
                DistanceFromRight = 0U,
            });
    }
}
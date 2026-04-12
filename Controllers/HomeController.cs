using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// YENİ KÜTÜPHANENİN REFERANSLARI
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace ImageToPdfAutoSize_CoreWebApp.Controllers
{
    public class HomeController : Controller
    {
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Convert(IFormFile imageFile)
        {
            if (imageFile == null || imageFile.Length == 0)
            {
                ViewBag.Message = "Please select an image file.";
                return View("Index");
            }

            using var stream = imageFile.OpenReadStream();
            using var img = Image.FromStream(stream);

            double widthPt = img.Width;
            double heightPt = img.Height;

            var doc = new PdfDocument();
            var page = doc.AddPage();
            page.Width = widthPt;
            page.Height = heightPt;

            using (var gfx = XGraphics.FromPdfPage(page))
            {
                stream.Position = 0; // Okuma işlemi öncesi başa sarıyoruz
                using (var xImg = XImage.FromStream(stream))
                {
                    gfx.DrawImage(xImg, 0, 0, widthPt, heightPt);
                }
            }

            using var ms = new MemoryStream();
            doc.Save(ms, false);
            ms.Position = 0;

            return File(ms.ToArray(), "application/pdf", Path.GetFileNameWithoutExtension(imageFile.FileName) + ".pdf");
        }

        [HttpPost]
        public IActionResult MergePdfs(List<IFormFile> pdfFiles)
        {
            if (pdfFiles == null || pdfFiles.Count == 0)
            {
                TempData["MergeError"] = "Please select at least one PDF file.";
                return RedirectToAction("Index");
            }

            if (pdfFiles.Count > 40)
            {
                TempData["MergeError"] = "Maximum 40 PDFs allowed.";
                return RedirectToAction("Index");
            }

            var outputDoc = new PdfDocument();
            List<string> failedFiles = new List<string>();

            foreach (var file in pdfFiles)
            {
                try
                {
                    using var ms = new MemoryStream();
                    file.CopyTo(ms);
                    ms.Position = 0;

                    // PdfDocumentOpenMode.Import birleştirme işlemleri için şarttır
                    using var inputDoc = PdfReader.Open(ms, PdfDocumentOpenMode.Import);

                    for (int i = 0; i < inputDoc.PageCount; i++)
                    {
                        outputDoc.AddPage(inputDoc.Pages[i]);
                    }
                }
                catch (Exception)
                {
                    // Şifreli, tamamen bozuk veya 0 byte'lık bir dosya gelirse sistem çökmesin.
                    failedFiles.Add(file.FileName);
                }
            }

            // Hiçbir dosya okunamadıysa boş indirme yaptırmayalım
            if (outputDoc.PageCount == 0)
            {
                TempData["MergeError"] = "Seçilen dosyalar bozuk veya şifreli olduğu için birleştirme yapılamadı.";
                return RedirectToAction("Index");
            }

            if (failedFiles.Count > 0)
            {
                TempData["MergeWarning"] = $"Şu dosyalar bozuk/şifreli olduğu için atlandı: {string.Join(", ", failedFiles)}";
            }

            using var msOutput = new MemoryStream();
            outputDoc.Save(msOutput, false);
            msOutput.Position = 0;

            return File(msOutput.ToArray(), "application/pdf", "Merged.pdf");
        }

        [HttpPost]
        public IActionResult ConvertMultiple(List<IFormFile> imageFiles)
        {
            if (imageFiles == null || imageFiles.Count == 0)
            {
                TempData["Error"] = "Please select at least one image file.";
                return RedirectToAction("Index");
            }

            var zipStream = new MemoryStream();
            using (var archive = new System.IO.Compression.ZipArchive(zipStream, System.IO.Compression.ZipArchiveMode.Create, true))
            {
                foreach (var imageFile in imageFiles)
                {
                    using var msImg = new MemoryStream();
                    imageFile.CopyTo(msImg);
                    msImg.Position = 0;

                    using var img = Image.FromStream(msImg);
                    double widthPt = img.Width;
                    double heightPt = img.Height;

                    var doc = new PdfDocument();
                    var page = doc.AddPage();
                    page.Width = widthPt;
                    page.Height = heightPt;

                    using (var gfx = XGraphics.FromPdfPage(page))
                    {
                        msImg.Position = 0;
                        using (var xImg = XImage.FromStream(msImg))
                        {
                            gfx.DrawImage(xImg, 0, 0, widthPt, heightPt);
                        }
                    }

                    using var msPdf = new MemoryStream();
                    doc.Save(msPdf, false);
                    msPdf.Position = 0;

                    var zipEntry = archive.CreateEntry(Path.GetFileNameWithoutExtension(imageFile.FileName) + ".pdf");
                    using var entryStream = zipEntry.Open();
                    msPdf.CopyTo(entryStream);
                }
            }

            zipStream.Position = 0;
            return File(zipStream.ToArray(), "application/zip", "ImagesAsPDFs.zip");
        }
    }
}
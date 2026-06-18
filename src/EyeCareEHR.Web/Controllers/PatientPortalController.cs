using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using EyeCareEHR.Core.Entities;
using EyeCareEHR.Infrastructure.Data;
using EyeCareEHR.Infrastructure.Services;

namespace EyeCareEHR.Web.Controllers
{
    /// <summary>
    /// Patient-facing self-service portal. Accessible only to logins with Role="PatientPortal"
    /// (ApplicationUser.PatientId links the login to its Patient chart).
    /// Covers: HIPAA / consent forms requiring e-signature, document uploads (ID, insurance card, etc.),
    /// upcoming appointments, messages, and read-only access to results/medications.
    /// </summary>
    [Authorize(Policy = "PatientPortalAccess")]
    public class PatientPortalController : Controller
    {
        private readonly EyeCareDbContext _db;
        private readonly UserManager<ApplicationUser> _users;
        private readonly IAuditService _audit;

        public PatientPortalController(EyeCareDbContext db, UserManager<ApplicationUser> um, IAuditService audit)
        { _db = db; _users = um; _audit = audit; }

        /// <summary>Resolves the Patient record linked to the logged-in portal account.</summary>
        private async Task<Patient?> CurrentPatientAsync()
        {
            var user = await _users.GetUserAsync(User);
            if (user?.PatientId == null) return null;
            return await _db.Patients
                .Include(p => p.Allergies)
                .FirstOrDefaultAsync(p => p.Id == user.PatientId.Value);
        }

        // ── Dashboard ────────────────────────────────────────────────────
        public async Task<IActionResult> Index()
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return RedirectToAction("Login", "Auth");

            var now = DateTime.UtcNow;

            ViewBag.Patient = patient;
            ViewBag.PendingSignatures = await _db.PatientDocuments
                .Where(d => d.PatientId == patient.Id && !d.IsSigned &&
                            (d.Category == "HIPAA Consent" || d.Category == "Consent"))
                .OrderBy(d => d.CreatedAt)
                .ToListAsync();

            ViewBag.UpcomingAppointments = await _db.Appointments
                .Where(a => a.PatientId == patient.Id && a.ScheduledStart >= now.Date &&
                            a.Status != "Cancelled")
                .OrderBy(a => a.ScheduledStart)
                .Take(5)
                .ToListAsync();

            ViewBag.RecentDocuments = await _db.PatientDocuments
                .Where(d => d.PatientId == patient.Id)
                .OrderByDescending(d => d.CreatedAt)
                .Take(8)
                .ToListAsync();

            ViewBag.UnreadMessages = await _db.SecureMessages
                .CountAsync(m => m.PatientId == patient.Id && m.Direction == "ProviderToPatient" && m.Status == "Unread");

            return View();
        }

        // ── Documents: list + HIPAA/consent e-signature + upload ───────────
        public async Task<IActionResult> Documents()
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return RedirectToAction("Login", "Auth");

            ViewBag.Patient = patient;
            return View(await _db.PatientDocuments
                .Where(d => d.PatientId == patient.Id)
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync());
        }

        public record PortalSignReq(Guid DocumentId);

        [HttpPost]
        public async Task<IActionResult> SignDocument([FromBody] PortalSignReq req)
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return Json(new { success = false, message = "Not authorized." });

            var doc = await _db.PatientDocuments.FirstOrDefaultAsync(d => d.Id == req.DocumentId && d.PatientId == patient.Id);
            if (doc == null) return Json(new { success = false, message = "Document not found." });

            doc.IsSigned      = true;
            doc.SignedBy      = patient.FullName;
            doc.SignedAt      = DateTime.UtcNow;
            doc.SignatureType = "Patient";
            await _db.SaveChangesAsync();

            await _audit.LogAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!,
                "SignConsentForm", "PatientDocument", doc.Id.ToString(), true, "PatientPortal", patient.PracticeId);

            return Json(new { success = true, signedAt = doc.SignedAt!.Value.ToString("MM/dd/yyyy HH:mm") });
        }

        [HttpPost]
        public async Task<IActionResult> UploadDocument(IFormFile file, string category, string? description)
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return RedirectToAction("Login", "Auth");

            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "Please choose a file to upload.";
                return RedirectToAction(nameof(Documents));
            }

            _db.PatientDocuments.Add(new PatientDocument
            {
                PatientId     = patient.Id,
                DocumentName  = file.FileName,
                DocumentType  = "PatientUpload",
                Category      = string.IsNullOrEmpty(category) ? "Other" : category,
                StoragePath   = $"uploads/{patient.Id}/{file.FileName}",
                MimeType      = file.ContentType,
                FileSizeBytes = file.Length,
                Description   = description,
                UploadedBy    = $"Patient Portal — {patient.FullName}"
            });
            await _db.SaveChangesAsync();

            await _audit.LogAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!,
                "UploadDocument", "PatientDocument", patient.Id.ToString(), true, "PatientPortal", patient.PracticeId);

            TempData["Success"] = "Document uploaded successfully.";
            return RedirectToAction(nameof(Documents));
        }

        // ── Read-only views ─────────────────────────────────────────────
        public async Task<IActionResult> Appointments()
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return RedirectToAction("Login", "Auth");
            ViewBag.Patient = patient;
            return View(await _db.Appointments
                .Include(a => a.Provider)
                .Where(a => a.PatientId == patient.Id)
                .OrderByDescending(a => a.ScheduledStart)
                .ToListAsync());
        }

        public async Task<IActionResult> Medications()
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return RedirectToAction("Login", "Auth");
            ViewBag.Patient = patient;
            return View(await _db.Prescriptions
                .Where(p => p.PatientId == patient.Id)
                .OrderByDescending(p => p.PrescribedDate)
                .ToListAsync());
        }

        public async Task<IActionResult> Results()
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return RedirectToAction("Login", "Auth");
            if (!patient.HipaaConsentSigned)
            {
                TempData["Info"] = "Please review and sign your consent forms before viewing results.";
                return RedirectToAction(nameof(Documents));
            }
            ViewBag.Patient = patient;
            return View(await _db.DiagnosticResults
                .Where(d => d.PatientId == patient.Id && d.IsReviewed)
                .OrderByDescending(d => d.PerformedAt)
                .ToListAsync());
        }

        public async Task<IActionResult> Messages()
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return RedirectToAction("Login", "Auth");
            ViewBag.Patient = patient;
            return View(await _db.SecureMessages
                .Where(m => m.PatientId == patient.Id)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync());
        }

        public record PortalMessageReq(string Subject, string Body);

        [HttpPost]
        public async Task<IActionResult> SendMessage([FromBody] PortalMessageReq req)
        {
            var patient = await CurrentPatientAsync();
            if (patient == null) return Json(new { success = false });

            _db.SecureMessages.Add(new SecureMessage
            {
                PatientId = patient.Id, Subject = req.Subject, Body = req.Body,
                Direction = "PatientToProvider", Status = "Unread"
            });
            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }
    }
}

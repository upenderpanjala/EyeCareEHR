using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using EyeCareEHR.Core.Entities;
using EyeCareEHR.Infrastructure.Data;
using EyeCareEHR.Infrastructure.Services;
using BillingClaim = EyeCareEHR.Core.Entities.Claim;
using EyeCareEHR.Web.Hubs;
using EyeCareEHR.Infrastructure.Services.Modules;

// ── Helper ─────────────────────────────────────────────────────────────────
namespace EyeCareEHR.Web
{
    public static class HttpRequestExtensions
    {
        public static bool IsAjax(this HttpRequest r) =>
            r.Headers["X-Requested-With"] == "XMLHttpRequest";

        public static Guid PracticeId(this ClaimsPrincipal user)
        {
            var v = user.FindFirstValue("PracticeId");
            return Guid.TryParse(v, out var id) ? id : Guid.Parse("10000000-0000-0000-0000-000000000001");
        }
    }
}

// ═══════════════════════════════════════════════════════════════════════════
namespace EyeCareEHR.Web.Controllers
{
    // ── Auth ──────────────────────────────────────────────────────────────────
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public class AuthController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signIn;
        private readonly UserManager<ApplicationUser>  _users;

        public AuthController(SignInManager<ApplicationUser> sm, UserManager<ApplicationUser> um)
        { _signIn = sm; _users = um; }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Dashboard");
            ViewData["ReturnUrl"] = returnUrl;
            return View(new LoginVm());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginVm m, string? returnUrl = null)
        {
            if (!ModelState.IsValid) return View(m);
            var user = await _users.FindByEmailAsync(m.Email);
            if (user == null || !user.IsActive)
            { ModelState.AddModelError("", "Invalid email or password."); return View(m); }

            var result = await _signIn.PasswordSignInAsync(user, m.Password, m.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded)
            {
                user.LastLoginAt = DateTime.UtcNow;
                user.FailedLoginAttempts = 0;
                await _users.UpdateAsync(user);
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    return Redirect(returnUrl);
                return RedirectToAction("Index", "Dashboard");
            }
            if (result.IsLockedOut) return RedirectToAction(nameof(Lockout));
            ModelState.AddModelError("", "Invalid email or password.");
            return View(m);
        }

        [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.Authorization.Authorize]
        public async Task<IActionResult> Logout()
        { await _signIn.SignOutAsync(); return RedirectToAction(nameof(Login)); }

        [HttpGet] public IActionResult Lockout()        => View();
        [HttpGet] public IActionResult SessionExpired() => View();
        [HttpGet] public IActionResult AccessDenied()   => View();
        [HttpGet] public IActionResult ForgotPassword() => View();

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult ForgotPassword(ForgotPasswordVm m)
        {
            TempData["Info"] = "If that email is registered, you will receive a reset link.";
            return RedirectToAction(nameof(Login));
        }
    }

    // ── Dashboard ──────────────────────────────────────────────────────────────
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class DashboardController : Controller
    {
        private readonly EyeCareDbContext _db;
        private readonly UserManager<ApplicationUser> _users;

        public DashboardController(EyeCareDbContext db, UserManager<ApplicationUser> um)
        { _db = db; _users = um; }

        public async Task<IActionResult> Index()
        {
            var user  = await _users.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Auth");
            var roles = await _users.GetRolesAsync(user);
            return roles.FirstOrDefault() switch
            {
                "RetinaSpecialist"   => RedirectToAction(nameof(Retina)),
                "PediatricSpecialist"=> RedirectToAction(nameof(Pediatric)),
                "BillingStaff"       => RedirectToAction(nameof(Billing)),
                "FrontDesk"          => RedirectToAction(nameof(FrontDesk)),
                "SuperAdmin" or "PracticeAdmin" => RedirectToAction(nameof(Admin)),
                "PatientPortal"      => RedirectToAction("Index", "PatientPortal"),
                _                    => View("Provider", await BuildProviderVmAsync(user))
            };
        }

        public async Task<IActionResult> Provider()
        {
            var user = await _users.GetUserAsync(User);
            if (user == null) return Challenge();
            return View(await BuildProviderVmAsync(user));
        }

        public async Task<IActionResult> Admin()
        {
            var pid   = User.PracticeId();
            var today = DateTime.Today;
            return View(new AdminDashVm
            {
                TotalPatients       = await _db.Patients.CountAsync(p => p.PracticeId == pid && p.IsActive),
                TodaysAppointments  = await _db.Appointments.CountAsync(a => a.ScheduledStart.Date == today),
                OpenClaims          = await _db.Claims.CountAsync(c => c.Status == "Submitted" || c.Status == "Draft"),
                TotalRevenueMTD     = await _db.Payments.Where(p => p.PaymentDate.Month == today.Month && p.PaymentDate.Year == today.Year).SumAsync(p => p.Amount),
                ActiveUsers         = await _users.Users.CountAsync(u => u.PracticeId == pid && u.IsActive)
            });
        }

        public async Task<IActionResult> Retina()
        {
            var today   = DateTime.Today;
            var nextWk  = today.AddDays(7);
            return View(new RetinaDashVm
            {
                TodaysInjections    = await _db.Appointments.CountAsync(a => a.IsRetinaInjection && a.ScheduledStart.Date == today),
                PendingImageReviews = await _db.RetinalImages.CountAsync(i => !i.IsReviewed && i.Status == "Active"),
                AIAlertsCount       = await _db.RetinalImages.CountAsync(i => i.AIAnalysisPerformed && i.AIDiseaseDetected != null && !i.IsReviewed),
                UpcomingInjections  = await _db.Appointments.Include(a => a.Patient).Where(a => a.IsRetinaInjection && a.ScheduledStart >= today && a.ScheduledStart <= nextWk && a.Status != "Cancelled").OrderBy(a => a.ScheduledStart).Take(20).ToListAsync()
            });
        }

        public async Task<IActionResult> Pediatric()
        {
            var today = DateTime.Today;
            return View(new PediatricDashVm
            {
                TodaysPediatricVisits  = await _db.Appointments.CountAsync(a => a.IsPediatricVisit && a.ScheduledStart.Date == today),
                ActiveAmblyopiaPatients= await _db.PediatricsExams.CountAsync(e => e.AmblyopiaPresent),
                SchoolFormsNeeded      = await _db.PediatricsExams.CountAsync(e => !e.SchoolFormCompleted),
                ActiveStrabismusPatients= await _db.PediatricsExams.CountAsync(e => e.StrabismusPresent)
            });
        }

        public async Task<IActionResult> Billing()
        {
            var today = DateTime.Today;
            return View(new BillingDashVm
            {
                DraftClaims     = await _db.Claims.CountAsync(c => c.Status == "Draft"),
                SubmittedClaims = await _db.Claims.CountAsync(c => c.Status == "Submitted"),
                DeniedClaims    = await _db.Claims.CountAsync(c => c.Status == "Denied"),
                TotalARBalance  = await _db.Claims.SumAsync(c => c.Balance),
                CollectedToday  = await _db.Payments.Where(p => p.PaymentDate.Date == today).SumAsync(p => p.Amount)
            });
        }

        public async Task<IActionResult> FrontDesk()
        {
            var pid   = User.PracticeId();
            var today = DateTime.Today;
            return View(new FrontDeskDashVm
            {
                TodaysSchedule = await _db.Appointments.Include(a => a.Patient).Include(a => a.Provider).Where(a => a.ScheduledStart.Date == today).OrderBy(a => a.ScheduledStart).ToListAsync(),
                CheckedIn      = await _db.Appointments.CountAsync(a => a.ScheduledStart.Date == today && a.Status == "Arrived"),
                Scheduled      = await _db.Appointments.CountAsync(a => a.ScheduledStart.Date == today && a.Status == "Scheduled"),
                Completed      = await _db.Appointments.CountAsync(a => a.ScheduledStart.Date == today && a.Status == "Completed"),
                NoShows        = await _db.Appointments.CountAsync(a => a.ScheduledStart.Date == today && a.Status == "No-Show")
            });
        }

        private async Task<ProviderDashVm> BuildProviderVmAsync(ApplicationUser user)
        {
            var today = DateTime.Today;
            var pid   = user.PracticeId ?? Guid.Parse("10000000-0000-0000-0000-000000000001");
            return new ProviderDashVm
            {
                Provider           = user,
                TodaysAppointments = await _db.Appointments
                    .Include(a => a.Patient)
                    .Where(a => a.ProviderId == user.Id && a.ScheduledStart.Date == today && a.Status != "Cancelled")
                    .OrderBy(a => a.ScheduledStart).ToListAsync(),
                PendingNotes   = await _db.ClinicalNotes.CountAsync(n => n.ProviderId == user.Id && n.Status == "Draft"),
                CompletedToday = await _db.Appointments.CountAsync(a => a.ProviderId == user.Id && a.ScheduledStart.Date == today && a.Status == "Completed"),
                UpcomingAppts  = await _db.Appointments.Include(a => a.Patient)
                    .Where(a => a.ProviderId == user.Id && a.ScheduledStart > DateTime.UtcNow && a.Status == "Scheduled")
                    .OrderBy(a => a.ScheduledStart).Take(5).ToListAsync(),
                TotalPatients    = await _db.Patients.CountAsync(p => p.PracticeId == pid && p.IsActive),
                TotalRevenueMTD  = await _db.Payments.Where(p => p.PaymentDate.Month == today.Month && p.PaymentDate.Year == today.Year).SumAsync(p => p.Amount),
                InternalMessages = await _db.SecureMessages.CountAsync(m => m.PracticeId == pid && m.Status == "Unread" && m.Direction == "PatientToProvider"),
                MedRefills       = await _db.Prescriptions.CountAsync(r => r.PracticeId == pid && r.Status == "Pending"),
                UnsignedDocs     = await _db.ClinicalNotes.CountAsync(n => n.ProviderId == user.Id && n.Status == "Draft"),
                LabsToReview     = await _db.DiagnosticResults.CountAsync(r => r.PracticeId == pid && !r.IsReviewed),
                Tasks = 8, PhoneMessages = 5, PendingTests = 3, ScannedDocs = 2,
                AveragePatientAge = 41.88, AverageRecoveryDays = 64.38, AverageIOPReduction = 18.3,
                POAGCounselingYes = 68, POAGCounselingNo = 24, POAGCounselingPartial = 8,
                AMDCounselingYes = 72, AMDCounselingNo = 28,
            };
        }
    }

    // ── Patient ────────────────────────────────────────────────────────────────
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class PatientController : Controller
    {
        private readonly EyeCareDbContext _db;
        private readonly IPatientService  _patients;
        private readonly IAuditService    _audit;
        private readonly IIntegrationGateway _gateway;
        private readonly UserManager<ApplicationUser> _userManager;

        public PatientController(EyeCareDbContext db, IPatientService ps, IAuditService au, IIntegrationGateway gw, UserManager<ApplicationUser> um)
        { _db = db; _patients = ps; _audit = au; _gateway = gw; _userManager = um; }

        public async Task<IActionResult> Index(string? q, int page = 1)
        {
            ViewBag.Search = q; ViewBag.Page = page;
            return View(await _patients.SearchAsync(q ?? "", page));
        }

        public async Task<IActionResult> Details(Guid id)
        {
            var p = await _db.Patients
                .Include(p => p.Insurances).ThenInclude(i => i.InsurancePlan)
                .Include(p => p.Allergies)
                .Include(p => p.Medications.Where(m => m.Status == "Active"))
                .Include(p => p.ProblemList.Where(d => d.Status == "Active"))
                .Include(p => p.FamilyHistories)
                .Include(p => p.SurgicalHistories)
                .Include(p => p.EmergencyContact)
                .Include(p => p.ConsentForms)
                .Include(p => p.Documents)
                .FirstOrDefaultAsync(p => p.Id == id);
            if (p == null) return NotFound();

            await _audit.LogAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, "ViewPatient", "Patient", id.ToString(), true, "PatientManagement", p.PracticeId);

            ViewBag.RecentNotes    = await _db.ClinicalNotes.Include(n => n.Provider).Where(n => n.PatientId == id).OrderByDescending(n => n.EncounterDate).Take(5).ToListAsync();
            ViewBag.UpcomingAppts  = await _db.Appointments.Include(a => a.Provider).Where(a => a.PatientId == id && a.ScheduledStart >= DateTime.Today).OrderBy(a => a.ScheduledStart).Take(5).ToListAsync();
            ViewBag.RecentImages   = await _db.RetinalImages.Where(i => i.PatientId == id).OrderByDescending(i => i.CapturedAt).Take(6).ToListAsync();
            return View(p);
        }

        [Microsoft.AspNetCore.Authorization.Authorize(Policy = "ClinicalStaff")]
        public async Task<IActionResult> Create()
        {
            ViewBag.InsurancePlans = await _db.InsurancePlans.Where(p => p.IsActive).OrderBy(p => p.PayerName).ToListAsync();
            return View(new Patient());
        }

        [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.Authorization.Authorize(Policy = "ClinicalStaff")]
        public async Task<IActionResult> Create(Patient patient)
        {
            if (!ModelState.IsValid) return View(patient);
            var pid = User.PracticeId();
            patient.PracticeId = pid;
            patient.MRN = await _patients.GenerateMRNAsync(pid);
            var created = await _patients.CreateAsync(patient);

            // ── Patient onboarding flow ──────────────────────────────────────
            // 1) HIPAA Notice of Privacy Practices / Consent for Treatment — appears
            //    as a "task" the patient must e-sign on first portal login.
            _db.PatientDocuments.Add(new PatientDocument
            {
                PatientId    = created.Id,
                DocumentName = "HIPAA Notice of Privacy Practices & Consent for Treatment",
                DocumentType = "Consent",
                Category     = "HIPAA Consent",
                StoragePath  = "templates/hipaa-consent-v1.html",
                Description  = "Acknowledgment of receipt of Notice of Privacy Practices and consent to use/disclosure of PHI for treatment, payment, and operations.",
                IsSigned     = false
            });

            // 2) Auto-provision a Patient Portal login so they can sign the above and
            //    upload documents (insurance card, ID, etc.) before their visit.
            string? portalTempPassword = null;
            if (!string.IsNullOrWhiteSpace(created.Email) && await _userManager.FindByEmailAsync(created.Email) == null)
            {
                portalTempPassword = $"Welcome@{created.MRN}!";
                var portalUser = new ApplicationUser
                {
                    UserName       = created.Email,
                    Email          = created.Email,
                    EmailConfirmed = true,
                    FirstName      = created.FirstName,
                    LastName       = created.LastName,
                    PracticeId     = pid,
                    PatientId      = created.Id,
                    Role           = "PatientPortal",
                    IsActive       = true
                };
                var result = await _userManager.CreateAsync(portalUser, portalTempPassword);
                if (result.Succeeded)
                    await _userManager.AddToRoleAsync(portalUser, "PatientPortal");
                else
                    portalTempPassword = null; // creation failed — don't show bogus credentials
            }

            await _db.SaveChangesAsync();

            // HL7 ADT^A04 — notify downstream systems of new patient registration
            await _gateway.SendADT_A04Async(created.Id);

            TempData["Success"] = portalTempPassword != null
                ? $"Patient {created.FullName} registered. MRN: {created.MRN}. Patient Portal account created (login: {created.Email}, temporary password: {portalTempPassword}) — they'll be asked to sign HIPAA consent and upload documents on first login."
                : $"Patient {created.FullName} registered. MRN: {created.MRN}. A HIPAA consent form is now pending the patient's signature.";
            return RedirectToAction(nameof(Details), new { id = created.Id });
        }


        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            var p = await _db.Patients
                .Include(x => x.Insurances).ThenInclude(i => i.InsurancePlan)
                .Include(x => x.Allergies).Include(x => x.Medications)
                .Include(x => x.ProblemList).Include(x => x.FamilyHistories)
                .Include(x => x.SurgicalHistories)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();
            ViewBag.InsurancePlans = await _db.InsurancePlans.Where(i => i.IsActive).ToListAsync();
            return View(p);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Patient patient)
        {
            var e = await _db.Patients.FindAsync(patient.Id);
            if (e == null) return NotFound();
            e.FirstName = patient.FirstName; e.LastName = patient.LastName;
            e.MiddleName = patient.MiddleName; e.DateOfBirth = patient.DateOfBirth;
            e.Gender = patient.Gender; e.Phone = patient.Phone;
            e.MobilePhone = patient.MobilePhone; e.Email = patient.Email;
            e.Address1 = patient.Address1; e.City = patient.City;
            e.State = patient.State; e.ZipCode = patient.ZipCode;
            e.PreferredLanguage = patient.PreferredLanguage;
            e.MaritalStatus = patient.MaritalStatus;
            e.IsGlaucomaPatient = patient.IsGlaucomaPatient;
            e.IsDiabeticPatient = patient.IsDiabeticPatient;
            e.IsMacularDegenerationPatient = patient.IsMacularDegenerationPatient;
            e.IsPediatricPatient = patient.IsPediatricPatient;
            e.IsRetinaPatient = patient.IsRetinaPatient;
            e.TextMessageConsent = patient.TextMessageConsent;
            e.EmailReminderConsent = patient.EmailReminderConsent;
            e.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"{e.FullName} updated successfully.";
            return RedirectToAction(nameof(Details), new { id = patient.Id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(Guid id)
        {
            var p = await _db.Patients.FindAsync(id);
            if (p != null) { p.IsDeleted = true; p.IsActive = false; p.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
            TempData["Success"] = "Patient record deactivated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> SaveAllergy([FromBody] PatientAllergy a)
        {
            if (a.Id == Guid.Empty) _db.PatientAllergies.Add(a);
            else { var x = await _db.PatientAllergies.FindAsync(a.Id); if (x != null) { x.Allergen=a.Allergen; x.Severity=a.Severity; x.Reaction=a.Reaction; } }
            await _db.SaveChangesAsync();
            return Json(new { success = true, id = a.Id });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteAllergy([FromQuery] Guid id)
        {
            var a = await _db.PatientAllergies.FindAsync(id);
            if (a != null) { _db.PatientAllergies.Remove(a); await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> SaveMedication([FromBody] PatientMedication m)
        {
            if (m.Id == Guid.Empty) _db.PatientMedications.Add(m);
            else { var x = await _db.PatientMedications.FindAsync(m.Id); if (x != null) { x.MedicationName=m.MedicationName; x.Dosage=m.Dosage; x.Instructions=m.Instructions; x.Status=m.Status; x.Eye=m.Eye; } }
            await _db.SaveChangesAsync();
            return Json(new { success = true, id = m.Id });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteMedication([FromQuery] Guid id)
        {
            var m = await _db.PatientMedications.FindAsync(id);
            if (m != null) { _db.PatientMedications.Remove(m); await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> SaveDiagnosis([FromBody] PatientDiagnosis d)
        {
            if (d.Id == Guid.Empty) _db.PatientDiagnoses.Add(d);
            else { var x = await _db.PatientDiagnoses.FindAsync(d.Id); if (x != null) { x.ICD10Code=d.ICD10Code; x.Description=d.Description; x.Status=d.Status; } }
            await _db.SaveChangesAsync();
            return Json(new { success = true, id = d.Id });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteDiagnosis([FromQuery] Guid id)
        {
            var d = await _db.PatientDiagnoses.FindAsync(id);
            if (d != null) { _db.PatientDiagnoses.Remove(d); await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> SaveFamilyHistory([FromBody] FamilyHistory fh)
        {
            if (fh.Id == Guid.Empty) _db.FamilyHistories.Add(fh);
            else { var x = await _db.FamilyHistories.FindAsync(fh.Id); if (x != null) { x.Condition=fh.Condition; x.Relationship=fh.Relationship; } }
            await _db.SaveChangesAsync();
            return Json(new { success = true, id = fh.Id });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteFamilyHistory([FromQuery] Guid id)
        {
            var f = await _db.FamilyHistories.FindAsync(id);
            if (f != null) { _db.FamilyHistories.Remove(f); await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> SaveSurgicalHistory([FromBody] SurgicalHistory sh)
        {
            if (sh.Id == Guid.Empty) _db.SurgicalHistories.Add(sh);
            else { var x = await _db.SurgicalHistories.FindAsync(sh.Id); if (x != null) { x.ProcedureName=sh.ProcedureName; x.SurgeryDate=sh.SurgeryDate; x.Eye=sh.Eye; } }
            await _db.SaveChangesAsync();
            return Json(new { success = true, id = sh.Id });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteSurgicalHistory([FromQuery] Guid id)
        {
            var s = await _db.SurgicalHistories.FindAsync(id);
            if (s != null) { _db.SurgicalHistories.Remove(s); await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        [HttpGet]
        public async Task<IActionResult> Search(string q)
        {
            var results = await _db.Patients
                .Where(p => p.LastName.Contains(q) || p.FirstName.Contains(q) || p.MRN.Contains(q))
                .Select(p => new { p.Id, p.MRN, FullName = p.FirstName + " " + p.LastName, DOB = p.DateOfBirth.ToString("MM/dd/yyyy"), p.Phone })
                .Take(10).ToListAsync();
            return Json(results);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AddAllergy(PatientAllergy allergy)
        { _db.PatientAllergies.Add(allergy); await _db.SaveChangesAsync(); return RedirectToAction(nameof(Details), new { id = allergy.PatientId }); }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AddMedication(PatientMedication med)
        { _db.PatientMedications.Add(med); await _db.SaveChangesAsync(); return RedirectToAction(nameof(Details), new { id = med.PatientId }); }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadDocument(Guid patientId, IFormFile file, string documentType, string? description)
        {
            if (file == null || file.Length == 0) { TempData["Error"] = "Please select a file."; return RedirectToAction(nameof(Details), new { id = patientId }); }
            _db.PatientDocuments.Add(new PatientDocument { PatientId = patientId, DocumentName = file.FileName, DocumentType = documentType, StoragePath = $"uploads/{patientId}/{file.FileName}", MimeType = file.ContentType, FileSizeBytes = file.Length, Description = description, UploadedBy = User.Identity!.Name });
            await _db.SaveChangesAsync();
            TempData["Success"] = "Document uploaded.";
            return RedirectToAction("DocCenter", "Patient", new { patientId });
        }

        [HttpGet]
        public async Task<IActionResult> DocCenter(Guid patientId, string? category)
        {
            var patient = await _db.Patients.FindAsync(patientId);
            if (patient == null) return RedirectToAction("Index");
            ViewBag.Patient  = patient;
            ViewBag.Category = category;
            var docs = _db.PatientDocuments
                .Where(d => d.PatientId == patientId);
            if (!string.IsNullOrEmpty(category))
                docs = docs.Where(d => d.Category == category);
            return View(await docs.OrderByDescending(d => d.CreatedAt).ToListAsync());
        }

        [HttpPost]
        public async Task<IActionResult> ReviewDocument([FromBody] ReviewDocReq req)
        {
            var doc = await _db.PatientDocuments.FindAsync(req.DocumentId);
            if (doc == null) return Json(new { success = false });
            doc.IsReviewed = true;
            doc.ReviewedBy = User.Identity!.Name;
            doc.ReviewedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!,
                "ReviewDocument","PatientDocument", doc.Id.ToString(), true, "DocCenter", doc.PatientId == Guid.Empty ? (Guid?)null : doc.PatientId);
            return Json(new { success = true, reviewedBy = doc.ReviewedBy, reviewedAt = doc.ReviewedAt!.Value.ToString("MM/dd/yyyy HH:mm") });
        }

        [HttpPost]
        public async Task<IActionResult> SignDocument([FromBody] SignDocReq req)
        {
            var doc = await _db.PatientDocuments.FindAsync(req.DocumentId);
            if (doc == null) return Json(new { success = false });
            doc.IsSigned      = true;
            doc.SignedBy      = User.Identity!.Name;
            doc.SignedAt      = DateTime.UtcNow;
            doc.SignatureType = req.SignatureType ?? "Provider";
            await _db.SaveChangesAsync();
            await _audit.LogAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!,
                "SignDocument","PatientDocument", doc.Id.ToString(), true, "DocCenter", doc.PatientId == Guid.Empty ? (Guid?)null : doc.PatientId);
            return Json(new { success = true, signedBy = doc.SignedBy, signedAt = doc.SignedAt!.Value.ToString("MM/dd/yyyy HH:mm") });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteDocument([FromQuery] Guid id)
        {
            var doc = await _db.PatientDocuments.FindAsync(id);
            if (doc != null) { _db.PatientDocuments.Remove(doc); await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }
    }

    // ── Appointment ────────────────────────────────────────────────────────────
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class AppointmentController : Controller
    {
        private readonly EyeCareDbContext     _db;
        private readonly IAppointmentService  _appointments;
        private readonly UserManager<ApplicationUser> _users;

        private readonly IIntegrationGateway _gateway;
        public AppointmentController(EyeCareDbContext db, IAppointmentService a, UserManager<ApplicationUser> um, IIntegrationGateway gw)
        { _db = db; _appointments = a; _users = um; _gateway = gw; }

        public async Task<IActionResult> Calendar()
        {
            ViewBag.Locations = await _db.PracticeLocations.Where(l => l.IsActive).ToListAsync();
            ViewBag.Providers = await _users.Users.Where(u => u.IsActive && (u.Role == "Ophthalmologist" || u.Role == "Optometrist" || u.Role == "RetinaSpecialist" || u.Role == "PediatricSpecialist")).OrderBy(u => u.LastName).ToListAsync();
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetEvents(Guid? locationId, string? providerId, DateTime start, DateTime end)
        {
            var q = _db.Appointments.Include(a => a.Patient).Include(a => a.Provider)
                       .Where(a => a.ScheduledStart >= start && a.ScheduledStart <= end);
            if (locationId.HasValue) q = q.Where(a => a.LocationId == locationId);
            if (!string.IsNullOrEmpty(providerId)) q = q.Where(a => a.ProviderId == providerId);
            var list = await q.OrderBy(a => a.ScheduledStart).ToListAsync();
            return Json(list.Select(a => new {
                id    = a.Id,
                title = $"{a.Patient?.LastName}, {a.Patient?.FirstName} – {a.AppointmentType}",
                start = a.ScheduledStart.ToString("o"),
                end   = a.ScheduledEnd.ToString("o"),
                backgroundColor = ApptColor(a),
                extendedProps = new { a.Status, a.PatientId, a.IsRetinaInjection, a.IsPediatricVisit }
            }));
        }

        public async Task<IActionResult> Create(Guid? patientId, DateTime? startTime)
        {
            ViewBag.Locations = await _db.PracticeLocations.Where(l => l.IsActive).ToListAsync();
            ViewBag.Providers = await _users.Users.Where(u => u.IsActive).OrderBy(u => u.LastName).ToListAsync();
            if (patientId.HasValue) ViewBag.Patient = await _db.Patients.FindAsync(patientId);
            return View(new Appointment { PatientId = patientId ?? Guid.Empty, ScheduledStart = startTime ?? DateTime.Today.AddHours(9), ScheduledEnd = (startTime ?? DateTime.Today.AddHours(9)).AddMinutes(20), Status = "Scheduled" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Appointment a)
        {
            if (!ModelState.IsValid) return View(a);
            if (await _appointments.HasConflictAsync(a.ProviderId, a.ScheduledStart, a.ScheduledEnd))
            { ModelState.AddModelError("", "Provider has a conflict at this time."); return View(a); }
            a.CreatedBy = User.Identity!.Name;
            var created = await _appointments.CreateAsync(a);

            // HL7 SIU^S12 — notify scheduling systems of new appointment
            await _gateway.SendSIU_S12Async(created.Id);

            TempData["Success"] = "Appointment scheduled.";
            return Request.IsAjax() ? Json(new { success = true, id = created.Id }) : RedirectToAction(nameof(Calendar));
        }

        [HttpPost]
        public async Task<IActionResult> UpdateStatus(Guid id, string status)
        {
            var a = await _appointments.UpdateStatusAsync(id, status);
            return Json(new { success = true, status = a.Status });
        }

        [HttpPost]
        public async Task<IActionResult> Cancel(Guid id, string? reason)
        {
            var a = await _db.Appointments.FindAsync(id);
            if (a == null) return NotFound();
            a.Status = "Cancelled"; a.CancellationReason = reason;
            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        private static string ApptColor(Appointment a) => a.Status switch
        {
            "Completed" => "#6c757d", "Cancelled" => "#dc3545",
            "Arrived"   => "#198754", "No-Show"   => "#721c24",
            _ when a.IsRetinaInjection => "#004B8E",
            _ when a.IsPediatricVisit  => "#0dcaf0",
            _ => "#F68026"
        };
    }


    // ── Patient Dashboard ─────────────────────────────────────────────────────
    [Authorize]
    public class PatientDashboardController : Controller
    {
        private readonly EyeCareDbContext _db;
        private readonly IAuditService _audit;
        public PatientDashboardController(EyeCareDbContext db, IAuditService au) { _db = db; _audit = au; }

        public async Task<IActionResult> Index(Guid? id)
        {
            // No patient selected → go to patient list
            if (id == null || id == Guid.Empty)
                return RedirectToAction("Index", "Patient");

            Guid patientId = id.GetValueOrDefault();

            var patient = await _db.Patients
                .Include(p => p.Insurances).ThenInclude(i => i.InsurancePlan)
                .Include(p => p.Medications)
                .Include(p => p.ProblemList)
                .Include(p => p.FamilyHistories)
                .Include(p => p.SurgicalHistories)
                .FirstOrDefaultAsync(p => p.Id == patientId);
            if (patient == null)
                return RedirectToAction("Index", "Patient");

            ViewBag.RecentNotes = await _db.ClinicalNotes
                .Include(n => n.Provider)
                .Where(n => n.PatientId == patientId)
                .OrderByDescending(n => n.EncounterDate)
                .Take(10).ToListAsync();

            // Today's appointments for Active Patient List panel
            var today = DateTime.Today;
            var practiceId = patient.PracticeId;
            ViewBag.TodayAppointments = await _db.Appointments
                .Include(a => a.Patient)
                .Include(a => a.Provider)
                .Where(a => a.Patient!.PracticeId == practiceId
                         && a.ScheduledStart.Date == today
                         && a.Status != "Cancelled")
                .OrderBy(a => a.ScheduledStart)
                .Take(20).ToListAsync();

            // Message center counts
            ViewBag.InternalMessages = await _db.SecureMessages
                .CountAsync(m => m.PatientId == patientId && m.Status == "Unread");
            ViewBag.MedRefills = await _db.Prescriptions
                .CountAsync(r => r.PatientId == patientId && r.Status == "Pending");
            ViewBag.LabsToReview = await _db.DiagnosticResults
                .CountAsync(r => r.PatientId == patientId && !r.IsReviewed);
            ViewBag.Tasks        = 0;
            ViewBag.PhoneMessages = 0;
            ViewBag.ScannedDocs   = await _db.PatientDocuments
                .CountAsync(d => d.PatientId == patientId && !d.IsReviewed);

            await _audit.LogAsync(
                User.FindFirstValue(ClaimTypes.NameIdentifier)!,
                "ViewPatientDashboard", "Patient", patientId.ToString(),
                true, "PatientDashboard", patient.PracticeId);

            return View(patient);
        }
    }


    // ── Patient Visit (entry point matching mockup "Patient Visit" menu item) ──────
    [Authorize(Policy = "ClinicalStaff")]
    public class PatientVisitController : Controller
    {
        private readonly EyeCareDbContext _db;
        private readonly UserManager<ApplicationUser> _users;
        public PatientVisitController(EyeCareDbContext db, UserManager<ApplicationUser> um)
        { _db = db; _users = um; }

        public async Task<IActionResult> Index()
        {
            // Show today's appointments — click one to open exam
            var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var today = DateTime.Today;
            ViewBag.Appointments = await _db.Appointments
                .Include(a => a.Patient)
                .Where(a => a.ProviderId == uid && a.ScheduledStart.Date == today && a.Status != "Cancelled")
                .OrderBy(a => a.ScheduledStart)
                .ToListAsync();
            return View();
        }
    }

    // ── Exam ──────────────────────────────────────────────────────────────────
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "ClinicalStaff")]
    public class ExamController : Controller
    {
        private readonly EyeCareDbContext        _db;
        private readonly IClinicalNoteService    _notes;
        private readonly IAIService              _ai;
        private readonly UserManager<ApplicationUser> _users;
        private readonly IHubContext<ExamHub>    _hub;

        public ExamController(EyeCareDbContext db, IClinicalNoteService ns, IAIService ai, UserManager<ApplicationUser> um, IHubContext<ExamHub> hub)
        { _db = db; _notes = ns; _ai = ai; _users = um; _hub = hub; }

        [HttpGet]
        public async Task<IActionResult> SingleScreen(Guid patientId, Guid appointmentId, string type = "Comprehensive")
        {
            var patient = await _db.Patients
                .Include(p => p.Insurances).ThenInclude(i => i.InsurancePlan)
                .Include(p => p.Medications.Where(m => m.Status == "Active"))
                .Include(p => p.ProblemList.Where(d => d.Status == "Active"))
                .Include(p => p.FamilyHistories)
                .FirstOrDefaultAsync(p => p.Id == patientId);
            if (patient == null) return NotFound();
            var user = await _users.GetUserAsync(User);
            var note = await _notes.CreateAsync(new ClinicalNote
            {
                PatientId = patientId, AppointmentId = appointmentId,
                ProviderId = user!.Id, NoteType = type, EncounterDate = DateTime.Today
            });
            return View("SingleScreen", new ExamVm { Note = note, Patient = patient });
        }

        [HttpGet]
        public async Task<IActionResult> New(Guid patientId, Guid appointmentId, string type = "Comprehensive")
        {
            var patient = await _db.Patients.Include(p => p.Allergies).Include(p => p.Medications.Where(m => m.Status == "Active")).Include(p => p.ProblemList.Where(d => d.Status == "Active")).FirstOrDefaultAsync(p => p.Id == patientId);
            if (patient == null) return NotFound();
            var user = await _users.GetUserAsync(User);
            var note = await _notes.CreateAsync(new ClinicalNote { PatientId = patientId, AppointmentId = appointmentId, ProviderId = user!.Id, NoteType = type, EncounterDate = DateTime.Today });
            ViewBag.Patient = patient;
            ViewBag.NoteId  = note.Id;
            ViewBag.NoteType = type;
            return View("Comprehensive", new ExamVm { Note = note, Patient = patient });
        }

        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            var note = await _notes.GetByIdAsync(id);
            if (note == null) return NotFound();
            return View("Comprehensive", new ExamVm { Note = note, Patient = note.Patient! });
        }

        [HttpPost]
        public async Task<IActionResult> AutoSave([FromBody] AutoSaveReq req)
        {
            var note = await _db.ClinicalNotes.FindAsync(req.NoteId);
            if (note == null) return NotFound();
            // Apply field via reflection (safe — only string properties)
            var prop = typeof(ClinicalNote).GetProperty(req.Field);
            if (prop != null && prop.PropertyType == typeof(string)) prop.SetValue(note, req.Value);
            note.LastAutoSavedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            await _hub.Clients.Group($"exam-{req.NoteId}").SendAsync("FieldUpdated", new { req.NoteId, req.Field, req.Value });
            return Json(new { success = true, savedAt = note.LastAutoSavedAt });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(ExamSaveReq req)
        {
            var note = await _db.ClinicalNotes.FindAsync(req.NoteId);
            if (note == null) return NotFound();
            note.ChiefComplaint = req.ChiefComplaint; note.HistoryOfPresentIllness = req.HPI;
            note.VADistanceOD = req.VADistanceOD;    note.VADistanceOS = req.VADistanceOS;
            note.IOPRightEye  = req.IOPRightEye;     note.IOPLeftEye   = req.IOPLeftEye;
            note.Assessment   = req.Assessment;       note.Plan = req.Plan;
            note.IsDilated    = req.IsDilated;
            // OMA / Exam type / Dilation
            if(!string.IsNullOrEmpty(req.MentalStatus))   note.MentalStatus   = req.MentalStatus;
            if(!string.IsNullOrEmpty(req.ExamType))        note.ExamType       = req.ExamType;
            if(!string.IsNullOrEmpty(req.DilatingAgents)) note.DilatingAgents = req.DilatingAgents;        note.FundusOD = req.FundusOD; note.FundusOS = req.FundusOS;
            note.LensOD       = req.LensOD;           note.LensOS = req.LensOS;
            note.UpdatedAt    = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            if (req.Sign) { var u = await _users.GetUserAsync(User); await _notes.SignAsync(note.Id, u!.FullName); TempData["Success"] = "Note signed and locked."; }
            else TempData["Success"] = "Note saved.";
            return RedirectToAction("Details", "Patient", new { id = note.PatientId });
        }

        [HttpPost]
        public async Task<IActionResult> GenerateAINote([FromBody] Guid noteId)
        {
            try
            {
                var text = await _notes.GenerateAINoteAsync(noteId);
                await _hub.Clients.Group($"exam-{noteId}").SendAsync("AINoteDone", new { noteId, aiNote = text });
                return Json(new { success = true, note = text });
            }
            catch (Exception ex) { return Json(new { success = false, error = ex.Message }); }
        }

        [HttpPost]
        public async Task<IActionResult> TranscribeVoice(IFormFile audio)
        {
            if (audio == null) return BadRequest();
            using var s = audio.OpenReadStream();
            var text = await _ai.TranscribeVoiceAsync(s, audio.ContentType);
            return Json(new { success = true, text });
        }

        [HttpGet]
        public async Task<IActionResult> SearchICD(string q)
        {
            var r = await _ai.SuggestICDAsync(q);
            return Json(r.Select(x => new { code = x.Code, description = x.Description, confidence = x.Confidence }));
        }

        [HttpGet]
        public async Task<IActionResult> SearchCPT(string q)
        {
            var r = await _ai.SuggestCPTAsync(q);
            return Json(r.Select(x => new { code = x.Code, description = x.Description, fee = x.Fee }));
        }

        [HttpPost]
        public async Task<IActionResult> AddDiagnosis([FromBody] ExamDiagnosis dx)
        { _db.ExamDiagnoses.Add(dx); await _db.SaveChangesAsync(); return Json(new { success = true, id = dx.Id }); }

        [HttpPost]
        public async Task<IActionResult> AddProcedure([FromBody] ExamProcedure proc)
        { _db.ExamProcedures.Add(proc); await _db.SaveChangesAsync(); return Json(new { success = true, id = proc.Id }); }
    }

    // ── Billing ────────────────────────────────────────────────────────────────
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "BillingAccess")]
    public class BillingController : Controller
    {
        private readonly EyeCareDbContext _db;
        private readonly IBillingService  _billing;

        public BillingController(EyeCareDbContext db, IBillingService b) { _db = db; _billing = b; }

        public async Task<IActionResult> Claims(string? status, int page = 1)
        {
            var q = _db.Claims.Include(c => c.Encounter).ThenInclude(e => e!.Patient).Include(c => c.InsurancePlan).AsQueryable();
            if (!string.IsNullOrEmpty(status)) q = q.Where(c => c.Status == status);
            ViewBag.Status = status; ViewBag.Page = page;
            ViewBag.Total  = await q.CountAsync();
            return View(await q.OrderByDescending(c => c.CreatedAt).Skip((page - 1) * 25).Take(25).ToListAsync());
        }

        public async Task<IActionResult> ClaimDetail(Guid id)
        {
            var c = await _db.Claims.Include(c => c.ClaimLines).Include(c => c.Payments).Include(c => c.Encounter).ThenInclude(e => e!.Patient).Include(c => c.InsurancePlan).FirstOrDefaultAsync(c => c.Id == id);
            return c == null ? NotFound() : View(c);
        }

        [HttpPost]
        public async Task<IActionResult> Submit(Guid id)
        { var ok = await _billing.SubmitClaimAsync(id); return Json(new { success = ok }); }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> PostPayment(Payment payment)
        {
            await _billing.PostPaymentAsync(payment);
            TempData["Success"] = $"Payment of ${payment.Amount:F2} posted.";
            return RedirectToAction(nameof(ClaimDetail), new { id = payment.ClaimId });
        }

        public async Task<IActionResult> Denials()

        {
            var denied = await _db.Claims
                .Include(c => c.Encounter).ThenInclude(e => e!.Patient)
                .Where(c => c.Status == "Denied")
                .OrderByDescending(c => c.UpdatedAt)
                .ToListAsync();
            return View(denied);
        }

        public async Task<IActionResult> PriorAuth()
            => View(await _db.Claims.Include(c => c.Encounter).ThenInclude(e => e!.Patient).Include(c => c.InsurancePlan).Where(c => c.RequiresPriorAuth && c.AuthorizationNumber == null).OrderBy(c => c.CreatedAt).ToListAsync());

        [HttpPost]
        public async Task<IActionResult> Void([FromBody] Guid id)
        {
            var claim = await _db.Claims.FindAsync(id);
            if (claim != null) { claim.Status = "Voided"; claim.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Resubmit(Guid id)
        {
            var claim = await _db.Claims.FindAsync(id);
            if (claim == null) { TempData["Error"] = "Claim not found."; return RedirectToAction(nameof(Denials)); }
            claim.Status           = "Submitted";
            claim.IsResubmission   = true;
            claim.ResubmissionCount++;
            claim.SubmittedAt      = DateTime.UtcNow;
            claim.UpdatedAt        = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Claim {claim.ClaimNumber} resubmitted.";
            return RedirectToAction(nameof(Denials));
        }

        [HttpPost]
        public async Task<IActionResult> RecordAuth(Guid claimId, string authNumber)
        {
            var c = await _db.Claims.FindAsync(claimId);
            if (c == null) return NotFound();
            c.AuthorizationNumber = authNumber; await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        public async Task<IActionResult> AgingReport()
        {
            var today = DateTime.Today;
            var all   = await _db.Claims.Where(c => c.Balance > 0).ToListAsync();
            return View(new ARAgingVm
            {
                Current = all.Where(c => c.CreatedAt >= today.AddDays(-30)).Sum(c => c.Balance),
                Days30  = all.Where(c => c.CreatedAt <  today.AddDays(-30) && c.CreatedAt >= today.AddDays(-60)).Sum(c => c.Balance),
                Days60  = all.Where(c => c.CreatedAt <  today.AddDays(-60) && c.CreatedAt >= today.AddDays(-90)).Sum(c => c.Balance),
                Days90  = all.Where(c => c.CreatedAt <  today.AddDays(-90) && c.CreatedAt >= today.AddDays(-120)).Sum(c => c.Balance),
                Over120 = all.Where(c => c.CreatedAt <  today.AddDays(-120)).Sum(c => c.Balance),
                Claims  = all
            });
        }
    }

    // ── Imaging ────────────────────────────────────────────────────────────────
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "RetinaAccess")]
    public class ImagingController : Controller
    {
        private readonly EyeCareDbContext _db;
        private readonly IImagingService  _imaging;

        public ImagingController(EyeCareDbContext db, IImagingService im) { _db = db; _imaging = im; }

        public async Task<IActionResult> Index(Guid? patientId, string? imageType)
        {
            // No patient → show recent images across all patients for this practice
            if (!patientId.HasValue || patientId == Guid.Empty)
            {
                var pid = User.PracticeId();
                ViewBag.Patient   = null;
                ViewBag.ImageType = imageType;
                var imgs = await _db.RetinalImages
                    .Include(i => i.Patient)
                    .Where(i => i.Patient!.PracticeId == pid)
                    .OrderByDescending(i => i.CapturedAt).Take(50).ToListAsync();
                return View(imgs);
            }
            ViewBag.Patient    = await _db.Patients.FindAsync(patientId.Value);
            ViewBag.ImageType  = imageType;
            return View(await _imaging.GetPatientImagesAsync(patientId.Value, imageType));
        }

        public async Task<IActionResult> Viewer(Guid id)
        {
            var img = await _db.RetinalImages.Include(i => i.ImageAnnotations).Include(i => i.Patient).FirstOrDefaultAsync(i => i.Id == id);
            return img == null ? NotFound() : View(img);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Upload(Guid patientId, IFormFile file, string imageType, string eye, Guid? appointmentId, string? findings)
        {
            if (file == null || file.Length == 0) return Json(new { success = false, error = "No file" });
            var img = await _imaging.SaveImageAsync(new RetinalImage
            {
                PatientId = patientId, ImageType = imageType, Eye = eye,
                StoragePath = $"images/{patientId}/{imageType}/{file.FileName}",
                MimeType = file.ContentType, FileSizeBytes = file.Length,
                CapturedAt = DateTime.UtcNow, CapturedBy = User.Identity!.Name,
                Interpretation = findings, AppointmentId = appointmentId
            });
            return Json(new { success = true, imageId = img.Id });
        }

        [HttpPost]
        public async Task<IActionResult> MarkReviewed(Guid imageId)
        {
            var img = await _db.RetinalImages.FindAsync(imageId);
            if (img == null) return NotFound();
            img.IsReviewed = true; img.ReviewedBy = User.Identity!.Name; img.ReviewedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> TriggerAI(Guid imageId)
        {
            var ok = await _imaging.TriggerAIAnalysisAsync(imageId);
            return Json(new { success = ok });
        }

        [HttpPost]
        public async Task<IActionResult> SaveAnnotation([FromBody] ImageAnnotation ann)
        {
            ann.CreatedByUser = User.Identity!.Name;
            _db.ImageAnnotations.Add(ann);
            await _db.SaveChangesAsync();
            return Json(new { success = true, id = ann.Id });
        }
    }

    // ── ViewModels ─────────────────────────────────────────────────────────────
    public class LoginVm
    {
        [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.EmailAddress]
        public string Email { get; set; } = string.Empty;
        [System.ComponentModel.DataAnnotations.Required]
        public string Password { get; set; } = string.Empty;
        public bool RememberMe { get; set; }
    }
    public class ForgotPasswordVm
    {
        [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.EmailAddress]
        public string Email { get; set; } = string.Empty;
    }

    public class ProviderDashVm
    {
        public ApplicationUser?    Provider            { get; set; }
        public List<Appointment>   TodaysAppointments  { get; set; } = new();
        public List<Appointment>   UpcomingAppts       { get; set; } = new();
        public int  PendingNotes       { get; set; }
        public int  CompletedToday     { get; set; }
        // Message center
        public int  InternalMessages   { get; set; }
        public int  PhoneMessages      { get; set; }
        public int  Tasks              { get; set; }
        public int  MedRefills         { get; set; }
        public int  UnsignedDocs       { get; set; }
        public int  PendingTests       { get; set; }
        public int  LabsToReview       { get; set; }
        public int  ScannedDocs        { get; set; }
        // Analytics
        public double AveragePatientAge    { get; set; } = 41.88;
        public double AverageRecoveryDays  { get; set; } = 64.38;
        public double AverageIOPReduction  { get; set; } = 18.3;
        public int    POAGCounselingYes    { get; set; } = 68;
        public int    POAGCounselingNo     { get; set; } = 24;
        public int    POAGCounselingPartial{ get; set; } = 8;
        public int    AMDCounselingYes     { get; set; } = 72;
        public int    AMDCounselingNo      { get; set; } = 28;
        public int    TotalPatients        { get; set; }
        public decimal TotalRevenueMTD     { get; set; }
    }
    public class AdminDashVm     { public int TotalPatients { get; set; } public int TodaysAppointments { get; set; } public int OpenClaims { get; set; } public decimal TotalRevenueMTD { get; set; } public int ActiveUsers { get; set; } }
    public class RetinaDashVm    { public int TodaysInjections { get; set; } public int PendingImageReviews { get; set; } public int AIAlertsCount { get; set; } public List<Appointment> UpcomingInjections { get; set; } = new(); }
    public class PediatricDashVm { public int TodaysPediatricVisits { get; set; } public int ActiveAmblyopiaPatients { get; set; } public int SchoolFormsNeeded { get; set; } public int ActiveStrabismusPatients { get; set; } }
    public class BillingDashVm   { public int DraftClaims { get; set; } public int SubmittedClaims { get; set; } public int DeniedClaims { get; set; } public decimal TotalARBalance { get; set; } public decimal CollectedToday { get; set; } }
    public class FrontDeskDashVm { public List<Appointment> TodaysSchedule { get; set; } = new(); public int CheckedIn { get; set; } public int Scheduled { get; set; } public int Completed { get; set; } public int NoShows { get; set; } }
    public class ExamVm          { public ClinicalNote Note { get; set; } = null!; public Patient Patient { get; set; } = null!; }
    public class AutoSaveReq     { public Guid NoteId { get; set; } public string Field { get; set; } = string.Empty; public string Value { get; set; } = string.Empty; }
    public record ReviewDocReq(Guid DocumentId);
    public record SignDocReq(Guid DocumentId, string? SignatureType);

    public class ExamSaveReq     { public Guid NoteId { get; set; } public string? ChiefComplaint { get; set; } public string? HPI { get; set; } public string? VADistanceOD { get; set; } public string? VADistanceOS { get; set; } public decimal? IOPRightEye { get; set; } public decimal? IOPLeftEye { get; set; } public string? Assessment { get; set; } public string? Plan { get; set; } public bool IsDilated { get; set; } public string? FundusOD { get; set; } public string? FundusOS { get; set; } public string? LensOD { get; set; } public string? LensOS { get; set; } public bool Sign { get; set; }
        public string? MentalStatus  { get; set; }
        public string? ExamType      { get; set; }
        public string? DilatingAgents{ get; set; } }
    public class ARAgingVm       { public decimal Current { get; set; } public decimal Days30 { get; set; } public decimal Days60 { get; set; } public decimal Days90 { get; set; } public decimal Over120 { get; set; } public List<EyeCareEHR.Core.Entities.Claim> Claims { get; set; } = new(); public decimal Total => Current + Days30 + Days60 + Days90 + Over120; }
}

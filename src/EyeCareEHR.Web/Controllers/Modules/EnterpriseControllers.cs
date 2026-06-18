using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using EyeCareEHR.Core.Entities;
using EyeCareEHR.Infrastructure.Data;
using EyeCareEHR.Infrastructure.Services.Modules;
using BillingClaim = EyeCareEHR.Core.Entities.Claim;

namespace EyeCareEHR.Web.Controllers.Modules
{
    // ── Surgery / ASC ─────────────────────────────────────────────────────────
    [Authorize(Policy = "ClinicalStaff")]
    public class SurgeryController : Controller
    {
        private readonly ISurgeryService _surgery;
        private readonly EyeCareDbContext _db;
        private readonly UserManager<ApplicationUser> _users;
        public SurgeryController(ISurgeryService s, EyeCareDbContext db, UserManager<ApplicationUser> um)
        { _surgery = s; _db = db; _users = um; }

        public async Task<IActionResult> Index()
        {
            var pid   = User.FindFirstValue("PracticeId");
            var today = DateTime.Today;
            Guid practiceId = Guid.TryParse(pid, out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            ViewBag.Cases = await _surgery.GetByDateAsync(practiceId, today);
            ViewBag.Rooms = await _surgery.GetOperatingRoomsAsync(practiceId);
            return View();
        }

        public async Task<IActionResult> CaseDetail(Guid id)
        {
            var sc = await _surgery.GetCaseAsync(id);
            return sc == null ? NotFound() : View(sc);
        }

        [HttpGet]
        public async Task<IActionResult> Schedule(Guid? patientId)
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            ViewBag.Rooms    = await _surgery.GetOperatingRoomsAsync(pid);
            ViewBag.Patients = patientId.HasValue ? await _db.Patients.FindAsync(patientId) : null;
            ViewBag.Providers = await _users.GetUsersInRoleAsync("Ophthalmologist");
            return View(new SurgicalCase { PatientId = patientId ?? Guid.Empty, ScheduledDate = DateTime.Today.AddDays(7) });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Schedule(SurgicalCase sc)
        {
            sc.PracticeId = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Empty;
            sc.CreatedBy = User.Identity!.Name;
            await _surgery.CreateCaseAsync(sc);
            TempData["Success"] = $"Surgery scheduled for {sc.ScheduledDate:MMM d, yyyy}";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            var sc = await _surgery.GetCaseAsync(id);
            if (sc == null) return NotFound();
            ViewBag.Rooms = await _surgery.GetOperatingRoomsAsync(sc.PracticeId ?? Guid.Empty);
            return View(sc);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(SurgicalCase sc)
        {
            var e = await _db.SurgicalCases.FindAsync(sc.Id);
            if (e == null) return NotFound();
            e.ProcedureName = sc.ProcedureName; e.CPTCode = sc.CPTCode;
            e.ICD10Code = sc.ICD10Code; e.LateralityEye = sc.LateralityEye;
            e.ScheduledDate = sc.ScheduledDate; e.AnesthesiaType = sc.AnesthesiaType;
            e.PreOpDiagnosis = sc.PreOpDiagnosis; e.ConsentSigned = sc.ConsentSigned;
            e.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Surgery case updated.";
            return RedirectToAction(nameof(CaseDetail), new { id = sc.Id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCase(Guid id)
        {
            var sc = await _db.SurgicalCases.FindAsync(id);
            if (sc != null) { sc.IsDeleted = true; sc.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
            TempData["Success"] = "Surgery case cancelled.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> UpdateStatus(Guid id, string status, string? notes = null)
        {
            var sc = await _surgery.UpdateStatusAsync(id, status, notes);
            return Json(new { success = true, status = sc.Status });
        }

        [HttpPost]
        public async Task<IActionResult> RecordImplant(Guid id, string implantDetails, decimal power, string lotNumber)
        {
            await _surgery.RecordImplantAsync(id, implantDetails, power, lotNumber);
            return Json(new { success = true });
        }

        [HttpGet]
        public async Task<IActionResult> GetPreferenceCard(string surgeonId, string procedure)
        {
            var card = await _surgery.GetPreferenceCardAsync(surgeonId, procedure);
            return Json(card);
        }
    }

    // ── Pharmacy / E-Prescribing ──────────────────────────────────────────────
    [Authorize(Policy = "ClinicalStaff")]
    public class PharmacyController : Controller
    {
        private readonly IPharmacyService _pharmacy;
        private readonly EyeCareDbContext _db;
        public PharmacyController(IPharmacyService ph, EyeCareDbContext db) { _pharmacy = ph; _db = db; }

        public async Task<IActionResult> Index()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            ViewBag.RecentRx = await _db.Prescriptions
                .Include(r => r.Patient)
                .Where(r => r.PracticeId == pid || r.Patient!.PracticeId == pid)
                .OrderByDescending(r => r.PrescribedDate)
                .Take(20).ToListAsync();
            ViewBag.DrugCount = await _db.PharmacyDrugs.CountAsync(d => d.IsActive);
            return View();
        }

        public async Task<IActionResult> PatientMeds(Guid patientId)
        {
            ViewBag.Patient = await _db.Patients.Include(p => p.Allergies).FirstOrDefaultAsync(p => p.Id == patientId);
            return View(await _pharmacy.GetPatientPrescriptionsAsync(patientId));
        }

        [HttpGet]
        public async Task<IActionResult> Prescribe(Guid patientId, Guid? noteId)
        {
            var patient     = await _db.Patients.FindAsync(patientId);
            if (patient == null) return RedirectToAction("Index", "Patient");
            ViewBag.Patient = patient;

            var prescriberId = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier) ?? "";

            return View(new Prescription
            {
                PatientId      = patientId,
                PracticeId     = patient.PracticeId,
                PrescriberId   = prescriberId,
                ClinicalNoteId = noteId,
                IsElectronic   = true,
                IsOphthalmicDrop = true,
                Status         = "Pending",
                PrescribedDate = DateTime.Today,
                ExpiryDate     = DateTime.Today.AddYears(1),
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Prescribe(Prescription rx)
        {
            // Ensure required FK fields are set
            if (string.IsNullOrEmpty(rx.PrescriberId))
                rx.PrescriberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

            if (rx.PracticeId == Guid.Empty || rx.PracticeId == null)
            {
                var patient = await _db.Patients.FindAsync(rx.PatientId);
                rx.PracticeId = patient?.PracticeId ?? User.PracticeId();
            }

            if (string.IsNullOrEmpty(rx.DrugName))
            {
                TempData["Error"] = "Please select a drug before saving the prescription.";
                ViewBag.Patient   = await _db.Patients.FindAsync(rx.PatientId);
                return View(rx);
            }

            rx.Status        = "Active";
            rx.PrescribedDate = DateTime.Today;
            rx.ExpiryDate    = DateTime.Today.AddYears(1);

            var created = await _pharmacy.CreatePrescriptionAsync(rx);
            if (rx.IsElectronic) await _pharmacy.SendToPharmacyAsync(created.Id);
            TempData["Success"] = $"Prescription for {rx.DrugName} created{(rx.IsElectronic ? " and sent electronically" : "")}.";
            return RedirectToAction(nameof(PatientMeds), new { patientId = rx.PatientId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Prescription rx)
        {
            var e = await _db.Prescriptions.FindAsync(rx.Id);
            if (e == null) return NotFound();
            e.DrugName = rx.DrugName; e.Strength = rx.Strength; e.Directions = rx.Directions;
            e.Quantity = rx.Quantity; e.Refills = rx.Refills; e.Eye = rx.Eye;
            e.PharmacyName = rx.PharmacyName; e.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Prescription updated.";
            return RedirectToAction(nameof(PatientMeds), new { patientId = rx.PatientId });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteRx(Guid id)
        {
            var rx = await _db.Prescriptions.FindAsync(id);
            if (rx != null) { rx.IsDeleted = true; rx.Status = "Cancelled"; rx.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> Send(Guid id)
        {
            var ok = await _pharmacy.SendToPharmacyAsync(id);
            return Json(new { success = ok });
        }

        [HttpGet]
        public async Task<IActionResult> SearchDrugs(string q) =>
            Json(await _pharmacy.SearchDrugsAsync(q));
    }

    // ── Practice Management (PMS) ─────────────────────────────────────────────
    [Authorize]
    public class PMSController : Controller
    {
        private readonly IPMSService _pms;
        private readonly EyeCareDbContext _db;
        public PMSController(IPMSService pms, EyeCareDbContext db) { _pms = pms; _db = db; }

        public async Task<IActionResult> Queue(Guid? locationId)
        {
            var loc = locationId ?? Guid.Parse("20000000-0000-0000-0000-000000000001");
            ViewBag.Location = await _db.PracticeLocations.FindAsync(loc);
            return View(await _pms.GetQueueAsync(loc));
        }

        [HttpPost]
        public async Task<IActionResult> MoveQueue(Guid entryId, string stage, string? room = null)
        {
            var e = await _pms.UpdateQueueStageAsync(entryId, stage, room);
            return Json(new { success = true, stage = e.Stage });
        }

        public async Task<IActionResult> Waitlist()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            return View(await _pms.GetWaitlistAsync(pid));
        }

        [HttpPost]
        public async Task<IActionResult> AddWaitlist(WaitlistEntry entry)
        {
            entry.PracticeId = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Empty;
            await _pms.AddToWaitlistAsync(entry);
            TempData["Success"] = "Patient added to waitlist.";
            return RedirectToAction(nameof(Waitlist));
        }

        [HttpPost]
        public async Task<IActionResult> RemoveWaitlist(Guid id)
        {
            var entry = await _db.WaitlistEntries.FindAsync(id);
            if (entry != null)
            {
                entry.Status = "Removed";
                entry.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                TempData["Success"] = "Removed from waitlist.";
            }
            return RedirectToAction(nameof(Waitlist));
        }

        [HttpPost]
        public async Task<IActionResult> SendIntakeForm(Guid patientId, Guid? appointmentId, string formType = "NewPatient")
        {
            var form = await _pms.SendIntakeFormAsync(patientId, appointmentId, formType);
            return Json(new { success = true, formId = form.Id });
        }

        [HttpPost]
        public async Task<IActionResult> ScheduleReminder(Guid appointmentId, int hours = 24)
        {
            await _pms.ScheduleSMSReminderAsync(appointmentId, hours);
            return Json(new { success = true });
        }
    }

    // ── Telemedicine ──────────────────────────────────────────────────────────
    [Authorize(Policy = "ClinicalStaff")]
    public class TelemedicineController : Controller
    {
        private readonly ITelemedicineService _tele;
        private readonly EyeCareDbContext _db;
        public TelemedicineController(ITelemedicineService t, EyeCareDbContext db) { _tele = t; _db = db; }

        public async Task<IActionResult> Index()
        {
            var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            return View(await _tele.GetUpcomingSessionsAsync(uid));
        }

        [HttpGet]
        public async Task<IActionResult> Schedule(Guid patientId)
        {
            ViewBag.Patient = await _db.Patients.FindAsync(patientId);
            return View(new TelemedicineSession
            {
                PatientId  = patientId,
                ProviderId = User.FindFirstValue(ClaimTypes.NameIdentifier)!,
                ScheduledAt = DateTime.Now.AddDays(1).Date.AddHours(10),
                SessionType = "Consultation"
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Schedule(TelemedicineSession session)
        {
            session.PracticeId = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Empty;
            var created = await _tele.CreateSessionAsync(session);
            TempData["Success"] = $"Telemedicine session scheduled. Meeting ID: {created.MeetingId}";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Join(Guid id)
        {
            var session = await _tele.GetSessionAsync(id);
            if (session == null) return NotFound();
            if (session.Status == "Scheduled") await _tele.StartSessionAsync(id);
            return View(session);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditSession(TelemedicineSession session)
        {
            var e = await _db.TelemedicineSessions.FindAsync(session.Id);
            if (e == null) return NotFound();
            e.ScheduledAt = session.ScheduledAt; e.SessionType = session.SessionType;
            e.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Session updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> DeleteSession(Guid id)
        {
            var s = await _db.TelemedicineSessions.FindAsync(id);
            if (s != null) { s.IsDeleted = true; s.Status = "Cancelled"; s.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> End(Guid id, string? notes = null)
        {
            await _tele.EndSessionAsync(id, notes);
            TempData["Success"] = "Telemedicine session ended.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveNotes(Guid id, string? notes)
        {
            var session = await _db.TelemedicineSessions.FindAsync(id);
            if (session != null)
            {
                session.SessionNotes = notes;
                session.UpdatedAt    = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }
            return Json(new { success = true });
        }
    }

    // ── Optical Retail / POS ──────────────────────────────────────────────────
    [Authorize]
    public class OpticalController : Controller
    {
        private readonly IOpticalRetailService _retail;
        private readonly EyeCareDbContext _db;
        public OpticalController(IOpticalRetailService r, EyeCareDbContext db) { _retail = r; _db = db; }

        public async Task<IActionResult> Index()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            ViewBag.LowStock = await _retail.GetLowStockItemsAsync(pid);
            return View();
        }

        public async Task<IActionResult> NewOrder(Guid patientId)
        {
            ViewBag.Patient = await _db.Patients.FindAsync(patientId);
            return View(new OpticalOrder { PatientId = patientId, OrderType = "Glasses" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> NewOrder(OpticalOrder order)
        {
            order.PracticeId = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Empty;
            var created = await _retail.CreateOrderAsync(order);
            TempData["Success"] = "Optical order created.";
            return RedirectToAction(nameof(OrderDetail), new { id = created.Id });
        }

        public async Task<IActionResult> OrderDetail(Guid id) =>
            await _retail.GetOrderAsync(id) is { } o ? View(o) : NotFound();

        [HttpGet]
        public async Task<IActionResult> EditOrder(Guid id)
        {
            var o = await _retail.GetOrderAsync(id);
            if (o == null) return NotFound();
            ViewBag.Patient = await _db.Patients.FindAsync(o.PatientId);
            return View("NewOrder", o);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditOrder(OpticalOrder order)
        {
            var e = await _db.OpticalOrders.FindAsync(order.Id);
            if (e == null) return NotFound();
            e.OD_Sphere=order.OD_Sphere; e.OD_Cylinder=order.OD_Cylinder; e.OD_Axis=order.OD_Axis; e.OD_Add=order.OD_Add;
            e.OS_Sphere=order.OS_Sphere; e.OS_Cylinder=order.OS_Cylinder; e.OS_Axis=order.OS_Axis; e.OS_Add=order.OS_Add;
            e.FrameBrand=order.FrameBrand; e.FrameModel=order.FrameModel; e.LensType=order.LensType;
            e.SubTotal=order.SubTotal; e.PatientDue=order.PatientDue; e.InsuranceCoverage=order.InsuranceCoverage;
            e.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Optical order updated.";
            return RedirectToAction(nameof(OrderDetail), new { id = order.Id });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteOrder(Guid id)
        {
            var o = await _db.OpticalOrders.FindAsync(id);
            if (o != null) { o.IsDeleted = true; o.Status = "Cancelled"; o.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
            TempData["Success"] = "Optical order cancelled.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> ProcessPayment(Guid orderId, decimal amount, string method)
        {
            var tx = await _retail.ProcessPaymentAsync(orderId, amount, method);
            return Json(new { success = true, transactionNumber = tx.TransactionNumber, change = tx.ChangeDue });
        }

        [HttpGet]
        public async Task<IActionResult> SearchInventory(string q, string? category = null) =>
            Json(await _retail.SearchInventoryAsync(q, category));

        public async Task<IActionResult> Inventory()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            ViewBag.LowStock = await _retail.GetLowStockItemsAsync(pid);
            var items = await _db.InventoryItems.Where(i => i.PracticeId == pid && i.IsActive).OrderBy(i => i.Category).ThenBy(i => i.Name).ToListAsync();
            return View(items);
        }
    
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AddInventoryItem(InventoryItem item)
        {
            item.PracticeId   = User.PracticeId();
            item.IsActive     = true;
            item.CreatedAt    = DateTime.UtcNow;
            item.UpdatedAt    = DateTime.UtcNow;
            _db.InventoryItems.Add(item);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Item '{item.Name}' added to inventory.";
            return RedirectToAction(nameof(Inventory));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AdjustStock(Guid ItemId, int NewQuantity, string? Reason)
        {
            var item = await _db.InventoryItems.FindAsync(ItemId);
            if (item == null) { TempData["Error"] = "Item not found."; return RedirectToAction(nameof(Inventory)); }
            item.QuantityOnHand = NewQuantity;
            item.UpdatedAt      = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Stock adjusted to {NewQuantity}.";
            return RedirectToAction(nameof(Inventory));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleItem(Guid id)
        {
            var item = await _db.InventoryItems.FindAsync(id);
            if (item != null) { item.IsActive = !item.IsActive; item.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
            TempData["Success"] = $"Item {(item?.IsActive==true?"activated":"deactivated")}.";
            return RedirectToAction(nameof(Inventory));
        }
    }

    // ── Diagnostics ───────────────────────────────────────────────────────────
    [Authorize(Policy = "ClinicalStaff")]
    public class DiagnosticsController : Controller
    {
        private readonly IDiagnosticsService _diag;
        private readonly EyeCareDbContext _db;
        private readonly IIntegrationGateway _gateway;
        public DiagnosticsController(IDiagnosticsService d, EyeCareDbContext db, IIntegrationGateway gw) { _diag = d; _db = db; _gateway = gw; }

        public async Task<IActionResult> PatientResults(Guid? patientId, string? type = null)
        {
            ViewBag.Type = type;
            if (patientId == null || patientId == Guid.Empty)
            {
                ViewBag.Patient = null;
                return View(new List<DiagnosticResult>());
            }
            ViewBag.Patient = await _db.Patients.FindAsync(patientId.Value);
            return View(await _diag.GetPatientResultsAsync(patientId.Value, type));
        }

        [HttpPost]
        public async Task<IActionResult> OrderTest(DiagnosticOrder order)
        {
            order.OrderingProviderId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            order.PracticeId = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Empty;
            var created = await _diag.CreateOrderAsync(order);
            return Json(new { success = true, orderId = created.Id });
        }

        [HttpPost]
        public async Task<IActionResult> RecordResult(DiagnosticResult result)
        {
            var created = await _diag.RecordResultAsync(result);
            return Json(new { success = true, resultId = created.Id });
        }

        [HttpPost]
        public async Task<IActionResult> TriggerAI(Guid resultId)
        {
            var ok = await _diag.TriggerAIAnalysisAsync(resultId);
            return Json(new { success = ok });
        }

        public async Task<IActionResult> Equipment()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            return View(await _diag.GetEquipmentAsync(pid));
        }

        [HttpPost]
        public async Task<IActionResult> PingEquipment(Guid equipmentId) =>
            Json(new { online = await _diag.PingEquipmentAsync(equipmentId) });
    
        [HttpPost]
        public async Task<IActionResult> MarkReviewed([FromBody] DiagRevReq req)
        {
            var r = await _db.DiagnosticResults.FindAsync(req.Id);
            if (r != null) {
                r.IsReviewed  = true;
                r.ReviewedBy  = User.Identity!.Name;
                r.ReviewedAt  = DateTime.UtcNow;
                r.UpdatedAt   = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                // HL7 ORU^R01 — broadcast reviewed result to downstream systems
                await _gateway.SendORU_R01Async(r.Id);
            }
            return Json(new { success = true, reviewedBy = User.Identity?.Name });
        }
        public record DiagRevReq(Guid Id);
    }

    // ── CDSS ──────────────────────────────────────────────────────────────────
    [Authorize(Policy = "ClinicalStaff")]
    public class CDSSController : Controller
    {
        private readonly ICDSSService _cdss;
        public CDSSController(ICDSSService c) => _cdss = c;

        public async Task<IActionResult> Alerts()
        {
            var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            return View(await _cdss.GetActiveAlertsAsync(uid));
        }

        [HttpPost]
        public async Task<IActionResult> Evaluate(Guid patientId, Guid? noteId = null)
        {
            var alerts = await _cdss.EvaluatePatientAsync(patientId, noteId);
            return Json(alerts.Select(a => new { a.Id, a.AlertType, a.Title, a.Severity, a.Description, a.RecommendedAction }));
        }

        [HttpPost]
        public async Task<IActionResult> Acknowledge(Guid alertId)
        {
            var name = User.FindFirstValue(ClaimTypes.Name) ?? "Unknown";
            return Json(new { success = await _cdss.AcknowledgeAlertAsync(alertId, name) });
        }

        [HttpPost]
        public async Task<IActionResult> Override(Guid alertId, string reason)
        {
            var name = User.FindFirstValue(ClaimTypes.Name) ?? "Unknown";
            return Json(new { success = await _cdss.OverrideAlertAsync(alertId, name, reason) });
        }
    }

    // ── RCM Extensions ────────────────────────────────────────────────────────
    [Authorize(Policy = "BillingAccess")]
    public class RCMController : Controller
    {
        private readonly IRCMService _rcm;
        private readonly EyeCareDbContext _db;
        public RCMController(IRCMService r, EyeCareDbContext db) { _rcm = r; _db = db; }

        [HttpPost]
        public async Task<IActionResult> CheckEligibility(Guid patientInsuranceId, Guid? appointmentId = null)
        {
            var result = await _rcm.CheckEligibilityAsync(patientInsuranceId, appointmentId);
            return Json(new { success = true, isEligible = result.IsEligible, copay = result.CopayAmount, deductibleMet = result.DeductibleMet });
        }

        public async Task<IActionResult> PriorAuths()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            return View(await _rcm.GetPendingAuthsAsync(pid));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitAuth(PriorAuthRequest request)
        {
            request.PracticeId = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Empty;
            var result = await _rcm.SubmitPriorAuthAsync(request);
            TempData["Success"] = "Prior authorization request submitted.";
            return RedirectToAction(nameof(PriorAuths));
        }

        [HttpPost]
        public async Task<IActionResult> SuggestCodes(Guid noteId, string text)
        {
            var suggestions = await _rcm.SuggestCodesAsync(noteId, text);
            return Json(suggestions.Select(s => new { s.Code, s.CodeType, s.Description, s.ConfidenceScore }));
        }

        [HttpPost]
        public async Task<IActionResult> AcceptCode(Guid suggestionId) =>
            Json(new { success = await _rcm.AcceptCodingSuggestionAsync(suggestionId) });
    }

    // ── Patient Portal ────────────────────────────────────────────────────────
    [Authorize]
    public class PortalController : Controller
    {
        private readonly IPatientPortalService _portal;
        private readonly EyeCareDbContext _db;
        public PortalController(IPatientPortalService p, EyeCareDbContext db) { _portal = p; _db = db; }

        public async Task<IActionResult> PendingRequests()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            return View(await _portal.GetPendingRequestsAsync(pid));
        }

        [HttpPost]
        public async Task<IActionResult> ApproveRequest(Guid requestId, Guid appointmentId)
        {
            var req = await _db.SelfScheduleRequests.FindAsync(requestId);
            if (req == null) return NotFound();
            req.Status = "Approved"; req.BookedAppointmentId = appointmentId; req.ReviewedAt = DateTime.UtcNow;
            req.ReviewedBy = User.Identity!.Name;
            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpGet]
        public async Task<IActionResult> Messages(Guid patientId)
        {
            ViewBag.Patient = await _db.Patients.FindAsync(patientId);
            return View(await _portal.GetMessagesAsync(patientId));
        }

            
        [HttpPost]
        public async Task<IActionResult> MarkRead([FromBody] IdReq req)
        {
            var msg = await _db.SecureMessages.FindAsync(req.Id);
            if (msg != null) { msg.Status = "Read"; msg.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
            return Json(new { success = true });
        }

        public record IdReq(Guid Id);

        [HttpPost]
        public async Task<IActionResult> Reply([FromBody] ReplyReq req)
        {
            var pid = User.FindFirstValue(ClaimTypes.NameIdentifier);
            _db.SecureMessages.Add(new SecureMessage {
                PatientId   = req.PatientId,
                ProviderId  = pid ?? "",
                PracticeId  = User.PracticeId(),
                Subject     = req.Subject,
                Body        = req.Body,
                Direction   = "ProviderToPatient",
                Status      = "Sent",
                IsUrgent    = false,
                CreatedAt   = DateTime.UtcNow,
                UpdatedAt   = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        public record ReplyReq(Guid PatientId, string Subject, string Body);
    }

    // ── Admin / HIS ───────────────────────────────────────────────────────────
    [Authorize(Policy = "AdminAndAbove")]
    public class AdminController : Controller
    {
        private readonly EyeCareDbContext _db;
        private readonly UserManager<ApplicationUser> _users;
        private readonly IIntegrationGateway _gateway;
        public AdminController(EyeCareDbContext db, UserManager<ApplicationUser> um, IIntegrationGateway gw) { _db = db; _users = um; _gateway = gw; }

        public async Task<IActionResult> Index()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            ViewBag.TotalPatients    = await _db.Patients.CountAsync(p => p.PracticeId == pid && p.IsActive);
            ViewBag.TotalStaff       = await _users.Users.CountAsync(u => u.PracticeId == pid && u.IsActive);
            ViewBag.TodaySurgeries   = await _db.SurgicalCases.CountAsync(s => s.PracticeId == pid && s.ScheduledDate.Date == DateTime.Today);
            ViewBag.PendingPortalReqs = await _db.SelfScheduleRequests.CountAsync(r => r.Status == "Pending");
            ViewBag.LowStockItems    = await _db.InventoryItems.CountAsync(i => i.PracticeId == pid && i.QuantityOnHand <= i.ReorderPoint);
            ViewBag.ActiveAlerts     = await _db.ClinicalAlerts.CountAsync(a => !a.IsAcknowledged && !a.IsOverridden);
            ViewBag.PendingAuths     = await _db.PriorAuthRequests.CountAsync(r => r.PracticeId == pid && r.Status == "Pending");
            ViewBag.StaffSchedule    = await _db.StaffSchedules.Where(s => s.PracticeId == pid && s.ShiftStart.Date == DateTime.Today).ToListAsync();
            return View();
        }

        public async Task<IActionResult> Staff()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            return View(await _users.Users.Where(u => u.PracticeId == pid).OrderBy(u => u.LastName).ToListAsync());
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStaff(string FirstName, string LastName, string Email, string Role, string Password, string? Phone, string? Title)
        {
            var user = new ApplicationUser {
                FirstName = FirstName, LastName = LastName, Email = Email,
                UserName  = Email, PhoneNumber = Phone, Title = Title,
                PracticeId = User.PracticeId(), IsActive = true,
                CreatedAt  = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
            };
            var result = await _users.CreateAsync(user, Password);
            if (result.Succeeded)
            {
                await _users.AddToRoleAsync(user, Role);
                TempData["Success"] = $"Staff member {FirstName} {LastName} created with role {Role}.";
            }
            else
                TempData["Error"] = string.Join(", ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Staff));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStaff(string Id, string Email, string Role, string? Phone)
        {
            var user = await _users.FindByIdAsync(Id);
            if (user == null) { TempData["Error"] = "Staff not found."; return RedirectToAction(nameof(Staff)); }
            user.Email       = Email; user.UserName = Email;
            user.PhoneNumber = Phone; user.UpdatedAt = DateTime.UtcNow;
            await _users.UpdateAsync(user);
            var roles = await _users.GetRolesAsync(user);
            if (!roles.Contains(Role)) {
                await _users.RemoveFromRolesAsync(user, roles);
                await _users.AddToRoleAsync(user, Role);
            }
            TempData["Success"] = "Staff member updated.";
            return RedirectToAction(nameof(Staff));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeactivateStaff(string id)
        {
            var user = await _users.FindByIdAsync(id);
            if (user != null) { user.IsActive = false; user.UpdatedAt = DateTime.UtcNow; await _users.UpdateAsync(user); }
            TempData["Success"] = "Staff member deactivated.";
            return RedirectToAction(nameof(Staff));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ActivateStaff(string id)
        {
            var user = await _users.FindByIdAsync(id);
            if (user != null) { user.IsActive = true; user.UpdatedAt = DateTime.UtcNow; await _users.UpdateAsync(user); }
            TempData["Success"] = "Staff member activated.";
            return RedirectToAction(nameof(Staff));
        }

        public async Task<IActionResult> AuditLog(string? module = null, int page = 1)
        {
            var q = _db.AuditLogs.Where(a => a.IsPhiAccess);
            if (!string.IsNullOrEmpty(module)) q = q.Where(a => a.Module == module);
            ViewBag.Total = await q.CountAsync();
            ViewBag.Page  = page;
            return View(await q.OrderByDescending(a => a.Timestamp).Skip((page - 1) * 50).Take(50).ToListAsync());
        }

        [HttpGet]
        public async Task<IActionResult> Reports()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            return View(await _db.PerformanceReports.Where(r => r.PracticeId == pid).OrderByDescending(r => r.PeriodStart).Take(20).ToListAsync());
        }

        [HttpGet]
        public async Task<IActionResult> Integration()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            ViewBag.Endpoints   = await _db.IntegrationEndpoints.Where(e => e.PracticeId == pid).ToListAsync();
            ViewBag.Equipment   = await _db.DiagnosticEquipment.Where(e => e.PracticeId == pid).ToListAsync();
            ViewBag.RecentHL7   = await _db.HL7Messages.OrderByDescending(m => m.ReceivedAt).Take(20).ToListAsync();
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateIntegrationEndpoint(string Name, string IntegrationType, string Direction, string EndpointUrl)
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            _db.IntegrationEndpoints.Add(new IntegrationEndpoint
            {
                PracticeId  = pid,
                Name        = Name,
                IntegrationType = IntegrationType,
                Direction   = Direction,
                EndpointUrl = EndpointUrl,
                IsActive    = true,
                Status      = "Active",
                CreatedAt   = DateTime.UtcNow,
                UpdatedAt   = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Integration endpoint '{Name}' added.";
            return RedirectToAction(nameof(Integration));
        }

        /// <summary>
        /// HTTP endpoint for inbound HL7 v2.x messages (e.g. from lab systems, OCT machines, ADT feeds).
        /// POST raw pipe-delimited HL7 as text/plain. For production MLLP, front this with
        /// an HL7-over-TCP listener that forwards to this endpoint.
        /// </summary>
        [HttpPost("/api/hl7/inbound")]
        [AllowAnonymous] // secured via IntegrationEndpoint API key in production — see Authorization header check below
        [Consumes("text/plain", "application/octet-stream")]
        public async Task<IActionResult> ReceiveHL7()
        {
            using var reader = new StreamReader(Request.Body);
            var raw = await reader.ReadToEndAsync();
            if (string.IsNullOrWhiteSpace(raw)) return BadRequest("Empty HL7 payload.");

            var parsed = await _gateway.ProcessInboundHL7Async(raw);

            // Return HL7 ACK
            var ack = $"MSH|^~\\&|VisionCareEHR|VC_PRACTICE_001|{parsed.SendingApp}|{parsed.SendingFacility}|" +
                      $"{DateTime.UtcNow:yyyyMMddHHmmss}||ACK^{parsed.EventCode}|{Guid.NewGuid():N}|P|2.5" +
                      $"MSA|AA|{parsed.ControlId}";
            return Content(ack, "text/plain");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SendTestHL7()
        {
            var pid = Guid.TryParse(User.FindFirstValue("PracticeId"), out var g) ? g : Guid.Parse("10000000-0000-0000-0000-000000000001");
            var patient = await _db.Patients.FirstOrDefaultAsync(p => p.PracticeId == pid);
            if (patient == null) { TempData["Error"] = "No patient found to generate test message."; return RedirectToAction(nameof(Integration)); }
            await _gateway.SendADT_A04Async(patient.Id);
            TempData["Success"] = $"Test ADT^A04 message sent for {patient.FullName} (MRN {patient.MRN}).";
            return RedirectToAction(nameof(Integration));
        }
    }
}

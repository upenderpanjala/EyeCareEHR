using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Text.Json;
using EyeCareEHR.Core.Entities;
using EyeCareEHR.Infrastructure.Data;

namespace EyeCareEHR.Infrastructure.Services.Modules
{
    // ════════════════════════════════════════════════════════════════════════
    // SURGERY / ASC SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface ISurgeryService
    {
        Task<SurgicalCase?> GetCaseAsync(Guid id);
        Task<List<SurgicalCase>> GetByDateAsync(Guid practiceId, DateTime date);
        Task<SurgicalCase> CreateCaseAsync(SurgicalCase sc);
        Task<SurgicalCase> UpdateStatusAsync(Guid id, string status, string? notes = null);
        Task<SurgicalCase> RecordImplantAsync(Guid id, string implantDetails, decimal power, string lotNumber);
        Task<List<OperatingRoom>> GetOperatingRoomsAsync(Guid practiceId);
        Task<SurgeonPreferenceCard?> GetPreferenceCardAsync(string surgeonId, string procedure);
    }

    public class SurgeryService : ISurgeryService
    {
        private readonly EyeCareDbContext _db;
        public SurgeryService(EyeCareDbContext db) => _db = db;

        public Task<SurgicalCase?> GetCaseAsync(Guid id) =>
            _db.SurgicalCases
               .Include(s => s.Patient).Include(s => s.OperatingRoom)
               .Include(s => s.Items).Include(s => s.PreferenceCard)
               .FirstOrDefaultAsync(s => s.Id == id);

        public Task<List<SurgicalCase>> GetByDateAsync(Guid practiceId, DateTime date) =>
            _db.SurgicalCases
               .Include(s => s.Patient).Include(s => s.OperatingRoom)
               .Where(s => s.PracticeId == practiceId && s.ScheduledDate.Date == date.Date)
               .OrderBy(s => s.ScheduledDate)
               .ToListAsync();

        public async Task<SurgicalCase> CreateCaseAsync(SurgicalCase sc)
        {
            _db.SurgicalCases.Add(sc);
            await _db.SaveChangesAsync();
            return sc;
        }

        public async Task<SurgicalCase> UpdateStatusAsync(Guid id, string status, string? notes = null)
        {
            var sc = await _db.SurgicalCases.FindAsync(id) ?? throw new KeyNotFoundException();
            sc.Status = status;
            if (status == "InProgress")  sc.ActualStartTime = DateTime.UtcNow;
            if (status == "Completed")   sc.ActualEndTime   = DateTime.UtcNow;
            if (status == "Discharged")  sc.DischargeTime   = DateTime.UtcNow;
            if (notes != null)           sc.IntraOpNotes    = notes;
            if (sc.ActualStartTime.HasValue && sc.ActualEndTime.HasValue)
                sc.DurationMinutes = (int)(sc.ActualEndTime.Value - sc.ActualStartTime.Value).TotalMinutes;
            await _db.SaveChangesAsync();
            return sc;
        }

        public async Task<SurgicalCase> RecordImplantAsync(Guid id, string implantDetails, decimal power, string lotNumber)
        {
            var sc = await _db.SurgicalCases.FindAsync(id) ?? throw new KeyNotFoundException();
            sc.ImplantDetails  = implantDetails;
            sc.ImplantPower    = power;
            sc.ImplantLotNumber = lotNumber;
            await _db.SaveChangesAsync();
            return sc;
        }

        public Task<List<OperatingRoom>> GetOperatingRoomsAsync(Guid practiceId) =>
            _db.OperatingRooms.Where(r => r.PracticeId == practiceId && r.IsActive).ToListAsync();

        public Task<SurgeonPreferenceCard?> GetPreferenceCardAsync(string surgeonId, string procedure) =>
            _db.SurgeonPreferenceCards
               .FirstOrDefaultAsync(c => c.SurgeonId == surgeonId && c.ProcedureName == procedure);
    }

    // ════════════════════════════════════════════════════════════════════════
    // PHARMACY / E-PRESCRIBING SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface IPharmacyService
    {
        Task<Prescription?> GetPrescriptionAsync(Guid id);
        Task<List<Prescription>> GetPatientPrescriptionsAsync(Guid patientId, bool activeOnly = true);
        Task<Prescription> CreatePrescriptionAsync(Prescription rx);
        Task<bool> SendToPharmacyAsync(Guid prescriptionId);
        Task<List<PharmacyDrug>> SearchDrugsAsync(string query);
        Task<bool> CheckDrugInteractionsAsync(Guid patientId, string newDrug);
    }

    public class PharmacyService : IPharmacyService
    {
        private readonly EyeCareDbContext _db;
        private readonly ILogger<PharmacyService> _log;
        public PharmacyService(EyeCareDbContext db, ILogger<PharmacyService> log) { _db = db; _log = log; }

        public Task<Prescription?> GetPrescriptionAsync(Guid id) =>
            _db.Prescriptions.Include(r => r.Patient).FirstOrDefaultAsync(r => r.Id == id);

        public Task<List<Prescription>> GetPatientPrescriptionsAsync(Guid patientId, bool activeOnly = true)
        {
            var q = _db.Prescriptions.Where(r => r.PatientId == patientId);
            if (activeOnly) q = q.Where(r => r.Status == "Active" || r.Status == "Pending");
            return q.OrderByDescending(r => r.PrescribedDate).ToListAsync();
        }

        public async Task<Prescription> CreatePrescriptionAsync(Prescription rx)
        {
            rx.PrescribedDate = DateTime.UtcNow;
            rx.ExpiryDate     = DateTime.UtcNow.AddMonths(12);
            _db.Prescriptions.Add(rx);
            await _db.SaveChangesAsync();
            return rx;
        }

        public async Task<bool> SendToPharmacyAsync(Guid id)
        {
            var rx = await _db.Prescriptions.FindAsync(id);
            if (rx == null) return false;
            // Integration point: NCPDP SCRIPT / Surescripts
            rx.Status = "Sent";
            rx.SentToPharmacyAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            _log.LogInformation("Prescription {Id} sent to pharmacy electronically", id);
            return true;
        }

        public Task<List<PharmacyDrug>> SearchDrugsAsync(string query) =>
            _db.PharmacyDrugs
               .Where(d => d.IsActive && (d.DrugName.Contains(query) || (d.GenericName != null && d.GenericName.Contains(query))))
               .OrderBy(d => d.DrugName).Take(20).ToListAsync();

        public async Task<bool> CheckDrugInteractionsAsync(Guid patientId, string newDrug)
        {
            var current = await _db.Prescriptions
                .Where(r => r.PatientId == patientId && (r.Status == "Active" || r.Status == "Sent"))
                .Select(r => r.DrugName).ToListAsync();
            // Stub: real integration would call a drug interaction API
            _log.LogInformation("Interaction check: {New} vs {Count} current meds", newDrug, current.Count);
            return false; // false = no interaction found
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    // PRACTICE MANAGEMENT (PMS) SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface IPMSService
    {
        Task<PatientIntakeForm> SendIntakeFormAsync(Guid patientId, Guid? appointmentId, string formType);
        Task<List<WaitlistEntry>> GetWaitlistAsync(Guid practiceId);
        Task<WaitlistEntry> AddToWaitlistAsync(WaitlistEntry entry);
        Task<List<QueueEntry>> GetQueueAsync(Guid locationId);
        Task<QueueEntry> UpdateQueueStageAsync(Guid entryId, string stage, string? room = null);
        Task ScheduleSMSReminderAsync(Guid appointmentId, int hoursBeforeAppt = 24);
    }

    public class PMSService : IPMSService
    {
        private readonly EyeCareDbContext _db;
        public PMSService(EyeCareDbContext db) => _db = db;

        public async Task<PatientIntakeForm> SendIntakeFormAsync(Guid patientId, Guid? appointmentId, string formType)
        {
            var form = new PatientIntakeForm
            {
                PatientId = patientId, AppointmentId = appointmentId,
                FormType = formType, Status = "Sent",
                SentAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(7)
            };
            _db.PatientIntakeForms.Add(form);
            await _db.SaveChangesAsync();
            return form;
        }

        public Task<List<WaitlistEntry>> GetWaitlistAsync(Guid practiceId) =>
            _db.WaitlistEntries
               .Include(w => w.Patient)
               .Where(w => w.PracticeId == practiceId && w.Status == "Waiting")
               .OrderBy(w => w.Priority).ThenBy(w => w.CreatedAt)
               .ToListAsync();

        public async Task<WaitlistEntry> AddToWaitlistAsync(WaitlistEntry entry)
        {
            _db.WaitlistEntries.Add(entry);
            await _db.SaveChangesAsync();
            return entry;
        }

        public Task<List<QueueEntry>> GetQueueAsync(Guid locationId) =>
            _db.QueueEntries
               .Include(q => q.Patient)
               .Where(q => q.LocationId == locationId && q.Status == "Waiting" && q.CheckedInAt.Date == DateTime.Today)
               .OrderBy(q => q.QueuePosition)
               .ToListAsync();

        public async Task<QueueEntry> UpdateQueueStageAsync(Guid entryId, string stage, string? room = null)
        {
            var entry = await _db.QueueEntries.FindAsync(entryId) ?? throw new KeyNotFoundException();
            entry.Stage = stage;
            if (stage == "Doctor") { entry.CalledAt = DateTime.UtcNow; entry.Room = room; }
            if (stage == "Completed") { entry.SeenAt = DateTime.UtcNow; entry.Status = "Completed"; entry.WaitMinutes = (int)(DateTime.UtcNow - entry.CheckedInAt).TotalMinutes; }
            await _db.SaveChangesAsync();
            return entry;
        }

        public async Task ScheduleSMSReminderAsync(Guid appointmentId, int hoursBeforeAppt = 24)
        {
            var appt = await _db.Appointments.Include(a => a.Patient).FirstOrDefaultAsync(a => a.Id == appointmentId);
            if (appt?.Patient == null || string.IsNullOrEmpty(appt.Patient.MobilePhone)) return;
            _db.SMSReminders.Add(new SMSReminder
            {
                PatientId = appt.PatientId, AppointmentId = appointmentId,
                Phone = appt.Patient.MobilePhone,
                Message = $"Reminder: You have an appointment at VisionCare on {appt.ScheduledStart:MMM d} at {appt.ScheduledStart:h:mm tt}. Reply CONFIRM or call (555) 800-2020.",
                ReminderType = "Appointment",
                ScheduledFor = appt.ScheduledStart.AddHours(-hoursBeforeAppt)
            });
            await _db.SaveChangesAsync();
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    // TELEMEDICINE SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface ITelemedicineService
    {
        Task<TelemedicineSession> CreateSessionAsync(TelemedicineSession session);
        Task<TelemedicineSession?> GetSessionAsync(Guid id);
        Task<List<TelemedicineSession>> GetUpcomingSessionsAsync(string providerId);
        Task<TelemedicineSession> StartSessionAsync(Guid id);
        Task<TelemedicineSession> EndSessionAsync(Guid id, string? notes = null);
        Task<string> GenerateMeetingLinkAsync(Guid sessionId);
    }

    public class TelemedicineService : ITelemedicineService
    {
        private readonly EyeCareDbContext _db;
        private readonly IConfiguration _cfg;
        public TelemedicineService(EyeCareDbContext db, IConfiguration cfg) { _db = db; _cfg = cfg; }

        public async Task<TelemedicineSession> CreateSessionAsync(TelemedicineSession session)
        {
            session.MeetingId       = Guid.NewGuid().ToString("N")[..12].ToUpper();
            session.MeetingPassword = Guid.NewGuid().ToString("N")[..6].ToUpper();
            session.MeetingUrl      = $"{_cfg["Telemedicine:BaseUrl"] ?? "https://meet.visioncareehr.com"}/session/{session.MeetingId}";
            session.VideoProvider   = _cfg["Telemedicine:Provider"] ?? "Custom";
            _db.TelemedicineSessions.Add(session);
            await _db.SaveChangesAsync();
            return session;
        }

        public Task<TelemedicineSession?> GetSessionAsync(Guid id) =>
            _db.TelemedicineSessions.Include(s => s.Patient).FirstOrDefaultAsync(s => s.Id == id);

        public Task<List<TelemedicineSession>> GetUpcomingSessionsAsync(string providerId) =>
            _db.TelemedicineSessions.Include(s => s.Patient)
               .Where(s => s.ProviderId == providerId && s.Status == "Scheduled" && s.ScheduledAt >= DateTime.UtcNow)
               .OrderBy(s => s.ScheduledAt).ToListAsync();

        public async Task<TelemedicineSession> StartSessionAsync(Guid id)
        {
            var s = await _db.TelemedicineSessions.FindAsync(id) ?? throw new KeyNotFoundException();
            s.Status = "InProgress"; s.StartedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return s;
        }

        public async Task<TelemedicineSession> EndSessionAsync(Guid id, string? notes = null)
        {
            var s = await _db.TelemedicineSessions.FindAsync(id) ?? throw new KeyNotFoundException();
            s.Status = "Completed"; s.EndedAt = DateTime.UtcNow;
            if (s.StartedAt.HasValue) s.DurationMinutes = (int)(DateTime.UtcNow - s.StartedAt.Value).TotalMinutes;
            if (notes != null) s.SessionNotes = notes;
            await _db.SaveChangesAsync();
            return s;
        }

        public async Task<string> GenerateMeetingLinkAsync(Guid sessionId)
        {
            var s = await _db.TelemedicineSessions.FindAsync(sessionId);
            return s?.MeetingUrl ?? string.Empty;
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    // OPTICAL RETAIL / POS SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface IOpticalRetailService
    {
        Task<OpticalOrder?> GetOrderAsync(Guid id);
        Task<List<OpticalOrder>> GetPatientOrdersAsync(Guid patientId);
        Task<OpticalOrder> CreateOrderAsync(OpticalOrder order);
        Task<OpticalOrder> UpdateStatusAsync(Guid id, string status);
        Task<POSTransaction> ProcessPaymentAsync(Guid orderId, decimal amount, string method);
        Task<List<InventoryItem>> SearchInventoryAsync(string query, string? category = null);
        Task<bool> AdjustInventoryAsync(Guid itemId, int quantity, string reason);
        Task<List<InventoryItem>> GetLowStockItemsAsync(Guid practiceId);
    }

    public class OpticalRetailService : IOpticalRetailService
    {
        private readonly EyeCareDbContext _db;
        public OpticalRetailService(EyeCareDbContext db) => _db = db;

        public Task<OpticalOrder?> GetOrderAsync(Guid id) =>
            _db.OpticalOrders.Include(o => o.Items).Include(o => o.Patient).FirstOrDefaultAsync(o => o.Id == id);

        public Task<List<OpticalOrder>> GetPatientOrdersAsync(Guid patientId) =>
            _db.OpticalOrders.Include(o => o.Items).Where(o => o.PatientId == patientId).OrderByDescending(o => o.CreatedAt).ToListAsync();

        public async Task<OpticalOrder> CreateOrderAsync(OpticalOrder order)
        {
            order.OrderedAt = DateTime.UtcNow;
            _db.OpticalOrders.Add(order);
            await _db.SaveChangesAsync();
            return order;
        }

        public async Task<OpticalOrder> UpdateStatusAsync(Guid id, string status)
        {
            var o = await _db.OpticalOrders.FindAsync(id) ?? throw new KeyNotFoundException();
            o.Status = status;
            if (status == "Dispensed") { o.DispensedAt = DateTime.UtcNow; }
            await _db.SaveChangesAsync();
            return o;
        }

        public async Task<POSTransaction> ProcessPaymentAsync(Guid orderId, decimal amount, string method)
        {
            var order = await _db.OpticalOrders.FindAsync(orderId) ?? throw new KeyNotFoundException();
            var tx = new POSTransaction
            {
                PatientId = order.PatientId, OpticalOrderId = orderId,
                PracticeId = order.PracticeId,
                TransactionNumber = $"POS-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}",
                SubTotal = order.SubTotal, Total = order.PatientDue,
                AmountPaid = amount, ChangeDue = Math.Max(0, amount - order.PatientDue),
                PaymentMethod = method, TransactionDate = DateTime.UtcNow
            };
            order.AmountPaid = amount;
            if (order.AmountPaid >= order.PatientDue) order.Status = "Paid";
            _db.POSTransactions.Add(tx);
            await _db.SaveChangesAsync();
            return tx;
        }

        public Task<List<InventoryItem>> SearchInventoryAsync(string query, string? category = null)
        {
            var q = _db.InventoryItems.Where(i => i.IsActive && (i.Name.Contains(query) || (i.SKU != null && i.SKU.Contains(query))));
            if (!string.IsNullOrEmpty(category)) q = q.Where(i => i.Category == category);
            return q.OrderBy(i => i.Name).Take(50).ToListAsync();
        }

        public async Task<bool> AdjustInventoryAsync(Guid itemId, int quantity, string reason)
        {
            var item = await _db.InventoryItems.FindAsync(itemId);
            if (item == null) return false;
            item.QuantityOnHand += quantity;
            if (item.QuantityOnHand < 0) item.QuantityOnHand = 0;
            await _db.SaveChangesAsync();
            return true;
        }

        public Task<List<InventoryItem>> GetLowStockItemsAsync(Guid practiceId) =>
            _db.InventoryItems.Where(i => i.PracticeId == practiceId && i.IsActive && i.QuantityOnHand <= i.ReorderPoint).OrderBy(i => i.QuantityOnHand).ToListAsync();
    }

    // ════════════════════════════════════════════════════════════════════════
    // DIAGNOSTICS SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface IDiagnosticsService
    {
        Task<DiagnosticOrder> CreateOrderAsync(DiagnosticOrder order);
        Task<DiagnosticResult> RecordResultAsync(DiagnosticResult result);
        Task<List<DiagnosticResult>> GetPatientResultsAsync(Guid patientId, string? equipmentType = null);
        Task<DiagnosticResult?> GetResultAsync(Guid id);
        Task<bool> TriggerAIAnalysisAsync(Guid resultId);
        Task<List<DiagnosticEquipment>> GetEquipmentAsync(Guid practiceId);
        Task<bool> PingEquipmentAsync(Guid equipmentId);
    }

    public class DiagnosticsService : IDiagnosticsService
    {
        private readonly EyeCareDbContext _db;
        private readonly ILogger<DiagnosticsService> _log;
        public DiagnosticsService(EyeCareDbContext db, ILogger<DiagnosticsService> log) { _db = db; _log = log; }

        public async Task<DiagnosticOrder> CreateOrderAsync(DiagnosticOrder order)
        {
            order.OrderedAt = DateTime.UtcNow;
            _db.DiagnosticOrders.Add(order);
            await _db.SaveChangesAsync();
            return order;
        }

        public async Task<DiagnosticResult> RecordResultAsync(DiagnosticResult result)
        {
            _db.DiagnosticResults.Add(result);
            if (result.DiagnosticOrderId.HasValue)
            {
                var order = await _db.DiagnosticOrders.FindAsync(result.DiagnosticOrderId.Value);
                if (order != null) { order.Status = "Completed"; order.PerformedAt = DateTime.UtcNow; }
            }
            await _db.SaveChangesAsync();
            return result;
        }

        public Task<List<DiagnosticResult>> GetPatientResultsAsync(Guid patientId, string? equipmentType = null)
        {
            var q = _db.DiagnosticResults.Where(r => r.PatientId == patientId);
            if (!string.IsNullOrEmpty(equipmentType)) q = q.Where(r => r.EquipmentType == equipmentType);
            return q.OrderByDescending(r => r.PerformedAt).ToListAsync();
        }

        public Task<DiagnosticResult?> GetResultAsync(Guid id) =>
            _db.DiagnosticResults.Include(r => r.Patient).Include(r => r.Order).FirstOrDefaultAsync(r => r.Id == id);

        public async Task<bool> TriggerAIAnalysisAsync(Guid resultId)
        {
            var r = await _db.DiagnosticResults.FindAsync(resultId);
            if (r == null) return false;
            r.AIAnalysisPerformed = true;
            r.AIFindings = "AI analysis queued — results pending from diagnostic AI pipeline.";
            await _db.SaveChangesAsync();
            _log.LogInformation("AI analysis triggered for diagnostic result {Id}", resultId);
            return true;
        }

        public Task<List<DiagnosticEquipment>> GetEquipmentAsync(Guid practiceId) =>
            _db.DiagnosticEquipment.Where(e => e.PracticeId == practiceId).OrderBy(e => e.Name).ToListAsync();

        public async Task<bool> PingEquipmentAsync(Guid equipmentId)
        {
            var eq = await _db.DiagnosticEquipment.FindAsync(equipmentId);
            if (eq == null) return false;
            // Stub: real impl sends DICOM C-ECHO or TCP ping
            eq.LastConnectedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return true;
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    // CDSS SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface ICDSSService
    {
        Task<List<ClinicalAlert>> EvaluatePatientAsync(Guid patientId, Guid? clinicalNoteId = null);
        Task<List<ClinicalAlert>> GetActiveAlertsAsync(string providerId);
        Task<bool> AcknowledgeAlertAsync(Guid alertId, string acknowledgedBy);
        Task<bool> OverrideAlertAsync(Guid alertId, string overriddenBy, string reason);
        Task<List<CDSSRule>> GetActiveRulesAsync(Guid? practiceId = null);
    }

    public class CDSSService : ICDSSService
    {
        private readonly EyeCareDbContext _db;
        private readonly ILogger<CDSSService> _log;
        public CDSSService(EyeCareDbContext db, ILogger<CDSSService> log) { _db = db; _log = log; }

        public async Task<List<ClinicalAlert>> EvaluatePatientAsync(Guid patientId, Guid? clinicalNoteId = null)
        {
            var alerts = new List<ClinicalAlert>();
            var patient = await _db.Patients
                .Include(p => p.ProblemList).Include(p => p.Medications).Include(p => p.Allergies)
                .FirstOrDefaultAsync(p => p.Id == patientId);
            if (patient == null) return alerts;

            // Rule: Diabetic patient overdue for retinal screening
            if (patient.IsDiabeticPatient)
            {
                var lastRetina = await _db.ClinicalNotes
                    .Where(n => n.PatientId == patientId && n.NoteType == "Retina")
                    .OrderByDescending(n => n.EncounterDate).FirstOrDefaultAsync();
                if (lastRetina == null || (DateTime.Today - lastRetina.EncounterDate).TotalDays > 365)
                {
                    alerts.Add(new ClinicalAlert
                    {
                        PatientId = patientId, ClinicalNoteId = clinicalNoteId,
                        TriggeredForProviderId = "system",
                        AlertType = "DiabeticScreening",
                        Title = "Diabetic Retinal Screening Due",
                        Description = "Patient is diabetic and has not had a retinal exam in over 12 months. Annual screening recommended.",
                        Severity = "Warning",
                        RecommendedAction = "Schedule dilated retinal exam",
                        EvidenceSource = "ADA Standards of Care 2024",
                        IsAIGenerated = false, PracticeId = patient.PracticeId
                    });
                }
            }

            // Rule: Glaucoma patient IOP threshold
            if (patient.IsGlaucomaPatient)
            {
                var lastIOP = await _db.ClinicalNotes
                    .Where(n => n.PatientId == patientId && n.IOPRightEye != null)
                    .OrderByDescending(n => n.EncounterDate).FirstOrDefaultAsync();
                if (lastIOP != null && (lastIOP.IOPRightEye > 21 || lastIOP.IOPLeftEye > 21))
                    alerts.Add(new ClinicalAlert
                    {
                        PatientId = patientId, ClinicalNoteId = clinicalNoteId,
                        TriggeredForProviderId = "system",
                        AlertType = "ElevatedIOP",
                        Title = "Elevated IOP Detected",
                        Description = $"IOP OD: {lastIOP.IOPRightEye} / OS: {lastIOP.IOPLeftEye} mmHg. Exceeds target for glaucoma patient.",
                        Severity = "Critical",
                        RecommendedAction = "Review glaucoma medications, consider VF and OCT RNFL",
                        IsAIGenerated = false, PracticeId = patient.PracticeId
                    });
            }

            // Rule: AMD patient injection follow-up
            if (patient.IsMacularDegenerationPatient)
            {
                var lastInjection = await _db.RetinaExams
                    .Where(r => r.InjectionPerformed && r.ClinicalNote != null && r.ClinicalNote.PatientId == patientId)
                    .OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync();
                if (lastInjection != null && (DateTime.Today - lastInjection.CreatedAt).TotalDays > 60)
                    alerts.Add(new ClinicalAlert
                    {
                        PatientId = patientId, ClinicalNoteId = clinicalNoteId,
                        TriggeredForProviderId = "system",
                        AlertType = "InjectionFollowUp",
                        Title = "Anti-VEGF Injection Follow-Up Due",
                        Description = "Patient with wet AMD has not received an injection in over 60 days.",
                        Severity = "Warning",
                        RecommendedAction = "Schedule OCT and consider injection",
                        IsAIGenerated = false, PracticeId = patient.PracticeId
                    });
            }

            if (alerts.Any())
            {
                _db.ClinicalAlerts.AddRange(alerts);
                await _db.SaveChangesAsync();
            }
            return alerts;
        }

        public Task<List<ClinicalAlert>> GetActiveAlertsAsync(string providerId) =>
            _db.ClinicalAlerts.Include(a => a.Patient)
               .Where(a => !a.IsAcknowledged && !a.IsOverridden)
               .OrderByDescending(a => a.CreatedAt).ToListAsync();

        public async Task<bool> AcknowledgeAlertAsync(Guid alertId, string acknowledgedBy)
        {
            var a = await _db.ClinicalAlerts.FindAsync(alertId);
            if (a == null) return false;
            a.IsAcknowledged = true; a.AcknowledgedBy = acknowledgedBy; a.AcknowledgedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> OverrideAlertAsync(Guid alertId, string overriddenBy, string reason)
        {
            var a = await _db.ClinicalAlerts.FindAsync(alertId);
            if (a == null) return false;
            a.IsOverridden = true; a.AcknowledgedBy = overriddenBy; a.OverrideReason = reason; a.AcknowledgedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return true;
        }

        public Task<List<CDSSRule>> GetActiveRulesAsync(Guid? practiceId = null) =>
            _db.CDSSRules.Where(r => r.IsActive && (r.PracticeId == null || r.PracticeId == practiceId)).OrderBy(r => r.Priority).ToListAsync();
    }

    // ════════════════════════════════════════════════════════════════════════
    // RCM EXTENSIONS SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface IRCMService
    {
        Task<EligibilityCheck> CheckEligibilityAsync(Guid patientInsuranceId, Guid? appointmentId = null);
        Task<PriorAuthRequest> SubmitPriorAuthAsync(PriorAuthRequest request);
        Task<List<PriorAuthRequest>> GetPendingAuthsAsync(Guid practiceId);
        Task<List<MedicalCodingSuggestion>> SuggestCodesAsync(Guid clinicalNoteId, string clinicalText);
        Task<bool> AcceptCodingSuggestionAsync(Guid suggestionId);
    }

    public class RCMService : IRCMService
    {
        private readonly EyeCareDbContext _db;
        private readonly ILogger<RCMService> _log;
        public RCMService(EyeCareDbContext db, ILogger<RCMService> log) { _db = db; _log = log; }

        public async Task<EligibilityCheck> CheckEligibilityAsync(Guid patientInsuranceId, Guid? appointmentId = null)
        {
            var ins = await _db.PatientInsurances.Include(i => i.InsurancePlan).FirstOrDefaultAsync(i => i.Id == patientInsuranceId);
            var check = new EligibilityCheck
            {
                PatientId = ins?.PatientId ?? Guid.Empty,
                PatientInsuranceId = patientInsuranceId,
                AppointmentId = appointmentId,
                RequestedAt = DateTime.UtcNow
            };
            // Stub: real impl calls X12 270/271 or payer API
            check.IsEligible            = true;
            check.CopayAmount           = ins?.Copay ?? 25m;
            check.DeductibleAmount      = ins?.Deductible ?? 500m;
            check.DeductibleMet         = ins?.DeductibleMet ?? 250m;
            check.VisionBenefitAvailable = true;
            check.Status                = "Verified";
            check.ReceivedAt            = DateTime.UtcNow;
            check.IsAutoVerified        = true;
            check.TransactionId         = Guid.NewGuid().ToString("N")[..12].ToUpper();
            _db.EligibilityChecks.Add(check);
            // Update insurance record
            if (ins != null) { ins.IsVerified = true; ins.LastVerifiedDate = DateTime.UtcNow; }
            await _db.SaveChangesAsync();
            return check;
        }

        public async Task<PriorAuthRequest> SubmitPriorAuthAsync(PriorAuthRequest request)
        {
            request.Status = "Submitted";
            request.SubmittedAt = DateTime.UtcNow;
            _db.PriorAuthRequests.Add(request);
            await _db.SaveChangesAsync();
            _log.LogInformation("Prior auth submitted for patient {PatientId} CPT {CPT}", request.PatientId, request.CPTCode);
            return request;
        }

        public Task<List<PriorAuthRequest>> GetPendingAuthsAsync(Guid practiceId) =>
            _db.PriorAuthRequests.Include(r => r.Patient)
               .Where(r => r.PracticeId == practiceId && (r.Status == "Pending" || r.Status == "Submitted"))
               .OrderBy(r => r.RequestedAt).ToListAsync();

        public async Task<List<MedicalCodingSuggestion>> SuggestCodesAsync(Guid clinicalNoteId, string clinicalText)
        {
            // Stub: real impl calls AI/NLP coding service
            var suggestions = new List<MedicalCodingSuggestion>
            {
                new() { ClinicalNoteId = clinicalNoteId, CodeType = "ICD10", Code = "H25.11", Description = "Age-related nuclear cataract, right eye", ConfidenceScore = 0.85m, IsAIGenerated = true },
                new() { ClinicalNoteId = clinicalNoteId, CodeType = "CPT",   Code = "92004",  Description = "Comprehensive eye exam, new patient",     ConfidenceScore = 0.92m, IsAIGenerated = true }
            };
            _db.CodingSuggestions.AddRange(suggestions);
            await _db.SaveChangesAsync();
            return suggestions;
        }

        public async Task<bool> AcceptCodingSuggestionAsync(Guid suggestionId)
        {
            var s = await _db.CodingSuggestions.FindAsync(suggestionId);
            if (s == null) return false;
            s.IsAccepted = true;
            await _db.SaveChangesAsync();
            return true;
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    // PATIENT PORTAL SERVICE
    // ════════════════════════════════════════════════════════════════════════
    public interface IPatientPortalService
    {
        Task<PatientPortalAccount?> GetAccountAsync(Guid patientId);
        Task<PatientPortalAccount> CreateAccountAsync(Guid patientId, string email, string password);
        Task<bool> SendSecureMessageAsync(SecureMessage message);
        Task<List<SecureMessage>> GetMessagesAsync(Guid patientId);
        Task<PatientSelfScheduleRequest> SubmitScheduleRequestAsync(PatientSelfScheduleRequest request);
        Task<List<PatientSelfScheduleRequest>> GetPendingRequestsAsync(Guid practiceId);
    }

    public class PatientPortalService : IPatientPortalService
    {
        private readonly EyeCareDbContext _db;
        public PatientPortalService(EyeCareDbContext db) => _db = db;

        public Task<PatientPortalAccount?> GetAccountAsync(Guid patientId) =>
            _db.PortalAccounts.FirstOrDefaultAsync(a => a.PatientId == patientId);

        public async Task<PatientPortalAccount> CreateAccountAsync(Guid patientId, string email, string password)
        {
            var account = new PatientPortalAccount
            {
                PatientId = patientId, Email = email,
                PasswordHash = BCryptHash(password),
                IsActive = true, IsVerified = false
            };
            _db.PortalAccounts.Add(account);
            var patient = await _db.Patients.FindAsync(patientId);
            if (patient != null) patient.HasPortalAccess = true;
            await _db.SaveChangesAsync();
            return account;
        }

        public async Task<bool> SendSecureMessageAsync(SecureMessage message)
        {
            _db.SecureMessages.Add(message);
            await _db.SaveChangesAsync();
            return true;
        }

        public Task<List<SecureMessage>> GetMessagesAsync(Guid patientId) =>
            _db.SecureMessages.Where(m => m.PatientId == patientId)
               .OrderByDescending(m => m.CreatedAt).ToListAsync();

        public async Task<PatientSelfScheduleRequest> SubmitScheduleRequestAsync(PatientSelfScheduleRequest request)
        {
            _db.SelfScheduleRequests.Add(request);
            await _db.SaveChangesAsync();
            return request;
        }

        public Task<List<PatientSelfScheduleRequest>> GetPendingRequestsAsync(Guid practiceId) =>
            _db.SelfScheduleRequests.Include(r => r.Patient)
               .Where(r => r.Status == "Pending")
               .OrderBy(r => r.CreatedAt).ToListAsync();

        private static string BCryptHash(string password) =>
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(password)); // Stub: use BCrypt in prod
    }

    // ════════════════════════════════════════════════════════════════════════
    // FHIR / HL7 INTEGRATION GATEWAY
    // ════════════════════════════════════════════════════════════════════════
    public interface IIntegrationGateway
    {
        Task<bool> SendHL7MessageAsync(string messageType, Guid patientId, object payload);
        Task<bool> SendADT_A04Async(Guid patientId);
        Task<bool> SendSIU_S12Async(Guid appointmentId);
        Task<bool> SendORU_R01Async(Guid diagnosticResultId);
        Task<FHIRResource?> GetFHIRResourceAsync(string resourceType, string fhirId);
        Task<bool> PublishFHIRResourceAsync(string resourceType, Guid patientId, object data);
        Task<bool> SendDICOMWorklistAsync(DiagnosticOrder order);
        Task<EyeCareEHR.Infrastructure.Services.Modules.HL7Helper.ParsedHL7> ProcessInboundHL7Async(string rawMessage, Guid? practiceId = null);
    }

    public class IntegrationGateway : IIntegrationGateway
    {
        private readonly EyeCareDbContext _db;
        private readonly ILogger<IntegrationGateway> _log;
        private readonly IConfiguration _cfg;
        public IntegrationGateway(EyeCareDbContext db, ILogger<IntegrationGateway> log, IConfiguration cfg)
        { _db = db; _log = log; _cfg = cfg; }

        const string SENDING_APP = "VisionCareEHR";
        const string SENDING_FACILITY = "VC_PRACTICE_001";

        public async Task<bool> SendHL7MessageAsync(string messageType, Guid patientId, object payload)
        {
            var patient = await _db.Patients.FindAsync(patientId);
            var msg = new HL7Message
            {
                MessageType = messageType, EventCode = messageType,
                MessageControlId = Guid.NewGuid().ToString("N")[..20].ToUpper(),
                RawMessage = JsonSerializer.Serialize(payload),
                Direction = "Outbound", PatientId = patientId,
                PatientMRN = patient?.MRN,
                SendingApplication = SENDING_APP, SendingFacility = SENDING_FACILITY,
                PracticeId = patient?.PracticeId,
                Status = "Sent", ReceivedAt = DateTime.UtcNow, ProcessedAt = DateTime.UtcNow
            };
            _db.HL7Messages.Add(msg);
            await _db.SaveChangesAsync();
            _log.LogInformation("HL7 {Type} sent for patient {PatientId}", messageType, patientId);
            return true;
        }

        public async Task<bool> SendADT_A04Async(Guid patientId)
        {
            var patient = await _db.Patients.FindAsync(patientId);
            if (patient == null) return false;
            var controlId = Guid.NewGuid().ToString("N")[..20].ToUpper();
            var raw = HL7Helper.BuildADT_A04(patient, SENDING_APP, SENDING_FACILITY, controlId);

            _db.HL7Messages.Add(new HL7Message
            {
                MessageType = "ADT", EventCode = "A04", MessageControlId = controlId,
                RawMessage = raw, Direction = "Outbound",
                PatientId = patientId, PatientMRN = patient.MRN,
                SendingApplication = SENDING_APP, SendingFacility = SENDING_FACILITY,
                PracticeId = patient.PracticeId, Status = "Sent",
                ReceivedAt = DateTime.UtcNow, ProcessedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            _log.LogInformation("HL7 ADT^A04 (patient registration) sent for MRN {MRN}", patient.MRN);
            return true;
        }

        public async Task<bool> SendSIU_S12Async(Guid appointmentId)
        {
            var appt = await _db.Appointments.Include(a => a.Patient).FirstOrDefaultAsync(a => a.Id == appointmentId);
            if (appt?.Patient == null) return false;
            var controlId = Guid.NewGuid().ToString("N")[..20].ToUpper();
            var raw = HL7Helper.BuildSIU_S12(appt, appt.Patient, SENDING_APP, SENDING_FACILITY, controlId);

            _db.HL7Messages.Add(new HL7Message
            {
                MessageType = "SIU", EventCode = "S12", MessageControlId = controlId,
                RawMessage = raw, Direction = "Outbound",
                PatientId = appt.PatientId, PatientMRN = appt.Patient.MRN,
                SendingApplication = SENDING_APP, SendingFacility = SENDING_FACILITY,
                PracticeId = appt.Patient.PracticeId, Status = "Sent",
                ReceivedAt = DateTime.UtcNow, ProcessedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            _log.LogInformation("HL7 SIU^S12 (appointment scheduled) sent for MRN {MRN}", appt.Patient.MRN);
            return true;
        }

        public async Task<bool> SendORU_R01Async(Guid diagnosticResultId)
        {
            var result = await _db.DiagnosticResults.FindAsync(diagnosticResultId);
            if (result == null) return false;
            var patient = await _db.Patients.FindAsync(result.PatientId);
            if (patient == null) return false;

            var controlId  = Guid.NewGuid().ToString("N")[..20].ToUpper();
            var flag       = (result.NormalAbnormal == "Abnormal") ? "A" : "N";
            var resultVal  = result.MeasurementValue1?.ToString("F2") ?? result.Interpretation ?? "";
            var units      = result.MeasurementUnit ?? "";
            var raw  = HL7Helper.BuildORU_R01(patient, result.TestName, result.TestName,
                resultVal, units, "", flag,
                SENDING_APP, SENDING_FACILITY, controlId);

            _db.HL7Messages.Add(new HL7Message
            {
                MessageType = "ORU", EventCode = "R01", MessageControlId = controlId,
                RawMessage = raw, Direction = "Outbound",
                PatientId = result.PatientId, PatientMRN = patient.MRN,
                SendingApplication = SENDING_APP, SendingFacility = SENDING_FACILITY,
                PracticeId = patient.PracticeId, Status = "Sent",
                ReceivedAt = DateTime.UtcNow, ProcessedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            _log.LogInformation("HL7 ORU^R01 (result) sent for MRN {MRN}, test {Test}", patient.MRN, result.TestName);
            return true;
        }

        public Task<FHIRResource?> GetFHIRResourceAsync(string resourceType, string fhirId) =>
            _db.FHIRResources.FirstOrDefaultAsync(r => r.ResourceType == resourceType && r.FHIRId == fhirId);

        public async Task<bool> PublishFHIRResourceAsync(string resourceType, Guid patientId, object data)
        {
            var existing = await _db.FHIRResources.FirstOrDefaultAsync(r => r.ResourceType == resourceType && r.PatientRef == patientId.ToString());
            if (existing != null)
            {
                existing.ResourceJson = JsonSerializer.Serialize(data);
                existing.VersionId = (int.TryParse(existing.VersionId, out var v) ? v + 1 : 1).ToString();
            }
            else
            {
                _db.FHIRResources.Add(new FHIRResource
                {
                    ResourceType = resourceType, FHIRId = Guid.NewGuid().ToString(),
                    VersionId = "1", ResourceJson = JsonSerializer.Serialize(data),
                    PatientRef = patientId.ToString(), Direction = "Outbound", Status = "Active"
                });
            }
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> SendDICOMWorklistAsync(DiagnosticOrder order)
        {
            // DICOM Modality Worklist — send MWL entry to equipment
            _log.LogInformation("DICOM MWL sent for order {OrderId} equipment {Type}", order.Id, order.EquipmentType);
            return await Task.FromResult(true);
        }

        public async Task<HL7Helper.ParsedHL7> ProcessInboundHL7Async(string rawMessage, Guid? practiceId = null)
        {
            var parsed = HL7Helper.Parse(rawMessage);

            // Try to match patient by MRN
            Guid? patientId = null;
            if (!string.IsNullOrEmpty(parsed.PatientMRN))
            {
                var patient = await _db.Patients.FirstOrDefaultAsync(p => p.MRN == parsed.PatientMRN);
                patientId = patient?.Id;
                practiceId ??= patient?.PracticeId;
            }

            var msg = new HL7Message
            {
                MessageType        = string.IsNullOrEmpty(parsed.MessageType) ? "UNKNOWN" : parsed.MessageType,
                EventCode          = string.IsNullOrEmpty(parsed.EventCode)   ? "UNKNOWN" : parsed.EventCode,
                MessageControlId   = string.IsNullOrEmpty(parsed.ControlId)   ? Guid.NewGuid().ToString("N")[..20] : parsed.ControlId,
                RawMessage         = rawMessage,
                ParsedJson         = JsonSerializer.Serialize(new {
                                         parsed.MessageType, parsed.EventCode, parsed.PatientMRN,
                                         parsed.PatientFirstName, parsed.PatientLastName,
                                         parsed.PatientDOB, parsed.PatientSex,
                                         segments = parsed.Segments.Keys.ToList()
                                     }),
                Direction          = "Inbound",
                SendingApplication = parsed.SendingApp,
                SendingFacility    = parsed.SendingFacility,
                PatientMRN         = parsed.PatientMRN,
                PatientId          = patientId,
                PracticeId         = practiceId,
                Status             = patientId != null ? "Processed" : "Received",
                ReceivedAt         = DateTime.UtcNow,
                ProcessedAt        = patientId != null ? DateTime.UtcNow : null
            };
            _db.HL7Messages.Add(msg);
            await _db.SaveChangesAsync();
            _log.LogInformation("Inbound HL7 {Type}^{Event} processed — MRN={MRN}, matched patient={Matched}",
                msg.MessageType, msg.EventCode, parsed.PatientMRN, patientId.HasValue);
            return parsed;
        }
    }
}

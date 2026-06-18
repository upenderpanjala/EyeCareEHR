using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using EyeCareEHR.Core.Entities;

namespace EyeCareEHR.Infrastructure.Data
{
    public class EyeCareDbContext : IdentityDbContext<ApplicationUser>
    {
        public EyeCareDbContext(DbContextOptions<EyeCareDbContext> options) : base(options) { }

        // Practice
        public DbSet<Practice>          Practices         => Set<Practice>();
        public DbSet<PracticeLocation>  PracticeLocations => Set<PracticeLocation>();
        public DbSet<ProviderSchedule>  ProviderSchedules => Set<ProviderSchedule>();
        public DbSet<ExamTemplate>      ExamTemplates     => Set<ExamTemplate>();

        // Patient
        public DbSet<Patient>           Patients          => Set<Patient>();
        public DbSet<EmergencyContact>  EmergencyContacts => Set<EmergencyContact>();
        public DbSet<InsurancePlan>     InsurancePlans    => Set<InsurancePlan>();
        public DbSet<PatientInsurance>  PatientInsurances => Set<PatientInsurance>();
        public DbSet<PatientAllergy>    PatientAllergies  => Set<PatientAllergy>();
        public DbSet<PatientMedication> PatientMedications=> Set<PatientMedication>();
        public DbSet<PatientDiagnosis>  PatientDiagnoses  => Set<PatientDiagnosis>();
        public DbSet<FamilyHistory>     FamilyHistories   => Set<FamilyHistory>();
        public DbSet<SurgicalHistory>   SurgicalHistories => Set<SurgicalHistory>();
        public DbSet<PatientVital>      PatientVitals     => Set<PatientVital>();
        public DbSet<ConsentForm>       ConsentForms      => Set<ConsentForm>();
        public DbSet<PatientDocument>   PatientDocuments  => Set<PatientDocument>();

        // Scheduling
        public DbSet<Appointment>       Appointments      => Set<Appointment>();

        // Clinical
        public DbSet<ClinicalNote>      ClinicalNotes     => Set<ClinicalNote>();
        public DbSet<PediatricsExam>    PediatricsExams   => Set<PediatricsExam>();
        public DbSet<RetinaExam>        RetinaExams       => Set<RetinaExam>();
        public DbSet<ExamDiagnosis>     ExamDiagnoses     => Set<ExamDiagnosis>();
        public DbSet<ExamProcedure>     ExamProcedures    => Set<ExamProcedure>();

        // Billing
        public DbSet<Encounter>         Encounters        => Set<Encounter>();
        public DbSet<Claim>             Claims            => Set<Claim>();
        public DbSet<ClaimLine>         ClaimLines        => Set<ClaimLine>();
        public DbSet<Payment>           Payments          => Set<Payment>();

        // Imaging
        public DbSet<RetinalImage>      RetinalImages     => Set<RetinalImage>();
        public DbSet<ImageAnnotation>   ImageAnnotations  => Set<ImageAnnotation>();

        // Integration
        public DbSet<HL7Message>        HL7Messages         => Set<HL7Message>();
        public DbSet<FHIRResource>      FHIRResources        => Set<FHIRResource>();
        public DbSet<IntegrationEndpoint> IntegrationEndpoints => Set<IntegrationEndpoint>();

        // Audit
        public DbSet<AuditLog>          AuditLogs         => Set<AuditLog>();

        // ── ASC / Surgery ─────────────────────────────────────────────────────
        public DbSet<SurgicalCase>            SurgicalCases          => Set<SurgicalCase>();
        public DbSet<OperatingRoom>           OperatingRooms         => Set<OperatingRoom>();
        public DbSet<SurgeonPreferenceCard>   SurgeonPreferenceCards => Set<SurgeonPreferenceCard>();
        public DbSet<SurgicalCaseItem>        SurgicalCaseItems      => Set<SurgicalCaseItem>();

        // ── Pharmacy ──────────────────────────────────────────────────────────
        public DbSet<Prescription>            Prescriptions          => Set<Prescription>();
        public DbSet<PharmacyDrug>            PharmacyDrugs          => Set<PharmacyDrug>();

        // ── PMS ───────────────────────────────────────────────────────────────
        public DbSet<PatientIntakeForm>       PatientIntakeForms     => Set<PatientIntakeForm>();
        public DbSet<WaitlistEntry>           WaitlistEntries        => Set<WaitlistEntry>();
        public DbSet<SMSReminder>             SMSReminders           => Set<SMSReminder>();
        public DbSet<QueueEntry>              QueueEntries           => Set<QueueEntry>();

        // ── Telemedicine ──────────────────────────────────────────────────────
        public DbSet<TelemedicineSession>     TelemedicineSessions   => Set<TelemedicineSession>();

        // ── Patient Portal ────────────────────────────────────────────────────
        public DbSet<PatientPortalAccount>        PortalAccounts       => Set<PatientPortalAccount>();
        public DbSet<SecureMessage>               SecureMessages       => Set<SecureMessage>();
        public DbSet<PatientSelfScheduleRequest>  SelfScheduleRequests => Set<PatientSelfScheduleRequest>();

        // ── Retail / Optical POS ──────────────────────────────────────────────
        public DbSet<OpticalOrder>            OpticalOrders          => Set<OpticalOrder>();
        public DbSet<OpticalOrderItem>        OpticalOrderItems      => Set<OpticalOrderItem>();
        public DbSet<InventoryItem>           InventoryItems         => Set<InventoryItem>();
        public DbSet<POSTransaction>          POSTransactions        => Set<POSTransaction>();

        // ── Diagnostics ───────────────────────────────────────────────────────
        public DbSet<DiagnosticOrder>         DiagnosticOrders       => Set<DiagnosticOrder>();
        public DbSet<DiagnosticResult>        DiagnosticResults      => Set<DiagnosticResult>();
        public DbSet<DiagnosticEquipment>     DiagnosticEquipment    => Set<DiagnosticEquipment>();

        // ── CDSS ──────────────────────────────────────────────────────────────
        public DbSet<ClinicalAlert>           ClinicalAlerts         => Set<ClinicalAlert>();
        public DbSet<CDSSRule>                CDSSRules              => Set<CDSSRule>();

        // ── RCM Extensions ────────────────────────────────────────────────────
        public DbSet<EligibilityCheck>        EligibilityChecks      => Set<EligibilityCheck>();
        public DbSet<PriorAuthRequest>        PriorAuthRequests      => Set<PriorAuthRequest>();
        public DbSet<MedicalCodingSuggestion> CodingSuggestions      => Set<MedicalCodingSuggestion>();

        // ── HIS / Admin ───────────────────────────────────────────────────────
        public DbSet<StaffSchedule>           StaffSchedules         => Set<StaffSchedule>();
        public DbSet<PerformanceReport>       PerformanceReports     => Set<PerformanceReport>();
        public DbSet<SystemAuditEvent>        SystemAuditEvents      => Set<SystemAuditEvent>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Rename ASP.NET Identity tables
            builder.Entity<ApplicationUser>().ToTable("Users");
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityRole>().ToTable("Roles");
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<string>>().ToTable("UserRoles");
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<string>>().ToTable("UserClaims");
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<string>>().ToTable("UserLogins");
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>>().ToTable("RoleClaims");
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<string>>().ToTable("UserTokens");

            // ApplicationUser → Practice (no cascade — practice can exist without users)
            builder.Entity<ApplicationUser>()
                .HasOne(u => u.Practice)
                .WithMany(p => p.Staff)
                .HasForeignKey(u => u.PracticeId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);

            // Patient indexes
            builder.Entity<Patient>(e =>
            {
                e.HasIndex(p => p.MRN).IsUnique();
                e.HasIndex(p => p.PracticeId);
                e.HasIndex(p => new { p.LastName, p.FirstName });
                e.HasIndex(p => p.DateOfBirth);
                // Ignore computed props
                e.Ignore(p => p.Age);
                e.Ignore(p => p.FullName);
            });

            // ApplicationUser computed prop
            builder.Entity<ApplicationUser>().Ignore(u => u.FullName);

            // Patient → Practice
            builder.Entity<Patient>()
                .HasOne(p => p.Practice)
                .WithMany(pr => pr.Patients)
                .HasForeignKey(p => p.PracticeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Patient → EmergencyContact (1:1)
            builder.Entity<Patient>()
                .HasOne(p => p.EmergencyContact)
                .WithOne(e => e.Patient)
                .HasForeignKey<EmergencyContact>(e => e.PatientId)
                .OnDelete(DeleteBehavior.Cascade);

            // Patient sub-collections
            builder.Entity<PatientInsurance>()
                .HasOne(i => i.Patient).WithMany(p => p.Insurances)
                .HasForeignKey(i => i.PatientId).OnDelete(DeleteBehavior.Cascade);

            builder.Entity<PatientAllergy>()
                .HasOne(a => a.Patient).WithMany(p => p.Allergies)
                .HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Cascade);

            builder.Entity<PatientMedication>()
                .HasOne(m => m.Patient).WithMany(p => p.Medications)
                .HasForeignKey(m => m.PatientId).OnDelete(DeleteBehavior.Cascade);

            builder.Entity<PatientDiagnosis>()
                .HasOne(d => d.Patient).WithMany(p => p.ProblemList)
                .HasForeignKey(d => d.PatientId).OnDelete(DeleteBehavior.Cascade);

            builder.Entity<FamilyHistory>()
                .HasOne(f => f.Patient).WithMany(p => p.FamilyHistories)
                .HasForeignKey(f => f.PatientId).OnDelete(DeleteBehavior.Cascade);

            builder.Entity<SurgicalHistory>()
                .HasOne(s => s.Patient).WithMany(p => p.SurgicalHistories)
                .HasForeignKey(s => s.PatientId).OnDelete(DeleteBehavior.Cascade);

            // Appointment indexes
            builder.Entity<Appointment>(e =>
            {
                e.HasIndex(a => new { a.ProviderId, a.ScheduledStart });
                e.HasIndex(a => a.PatientId);
                e.HasIndex(a => a.Status);
                e.HasIndex(a => a.ScheduledStart);
            });

            // Appointment → Patient (restrict to avoid cascade cycles)
            builder.Entity<Appointment>()
                .HasOne(a => a.Patient).WithMany(p => p.Appointments)
                .HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);

            // Appointment → ClinicalNote (no cascade)
            builder.Entity<Appointment>()
                .HasOne(a => a.ClinicalNote).WithOne(n => n.Appointment)
                .HasForeignKey<ClinicalNote>(n => n.AppointmentId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired(false);

            // Encounter → Appointment (no cascade)
            builder.Entity<Encounter>()
                .HasOne<Appointment>()
                .WithMany()
                .HasForeignKey(e => e.AppointmentId)
                .OnDelete(DeleteBehavior.NoAction);

            // ClinicalNote indexes
            builder.Entity<ClinicalNote>(e =>
            {
                e.HasIndex(n => n.PatientId);
                e.HasIndex(n => n.EncounterDate);
                e.HasIndex(n => n.Status);
            });

            // ClinicalNote → Patient (restrict)
            builder.Entity<ClinicalNote>()
                .HasOne(n => n.Patient).WithMany(p => p.ClinicalNotes)
                .HasForeignKey(n => n.PatientId).OnDelete(DeleteBehavior.Restrict);

            // PediatricsExam 1:1 ClinicalNote
            builder.Entity<PediatricsExam>()
                .HasOne(pe => pe.ClinicalNote).WithOne(cn => cn.PediatricsExam)
                .HasForeignKey<PediatricsExam>(pe => pe.ClinicalNoteId)
                .OnDelete(DeleteBehavior.Cascade);

            // RetinaExam 1:1 ClinicalNote
            builder.Entity<RetinaExam>()
                .HasOne(re => re.ClinicalNote).WithOne(cn => cn.RetinaExam)
                .HasForeignKey<RetinaExam>(re => re.ClinicalNoteId)
                .OnDelete(DeleteBehavior.Cascade);

            // Claim indexes
            builder.Entity<Claim>(e =>
            {
                e.HasIndex(c => c.Status);
                e.HasIndex(c => c.PatientId);
                e.HasIndex(c => c.ClaimNumber);
            });

            // RetinalImage indexes
            builder.Entity<RetinalImage>(e =>
            {
                e.HasIndex(i => i.PatientId);
                e.HasIndex(i => i.ImageType);
                e.HasIndex(i => i.CapturedAt);
            });

            builder.Entity<RetinalImage>()
                .HasOne(i => i.Patient).WithMany(p => p.RetinalImages)
                .HasForeignKey(i => i.PatientId).OnDelete(DeleteBehavior.Restrict);

            // HL7 indexes
            builder.Entity<HL7Message>(e =>
            {
                e.HasIndex(m => m.MessageControlId);
                e.HasIndex(m => m.Status);
                e.HasIndex(m => m.ReceivedAt);
                e.HasIndex(m => m.PatientMRN);
            });

            // FHIR unique index
            builder.Entity<FHIRResource>()
                .HasIndex(r => new { r.ResourceType, r.FHIRId }).IsUnique();

            // AuditLog indexes
            builder.Entity<AuditLog>(e =>
            {
                e.HasIndex(a => a.UserId);
                e.HasIndex(a => a.Timestamp);
                e.HasIndex(a => a.IsPhiAccess);
            });

            // AuditLog → User (no cascade to avoid identity cascade issues)
            builder.Entity<AuditLog>()
                .HasOne(a => a.User).WithMany(u => u.AuditLogs)
                .HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);

            // ── Enterprise Module FK configurations ───────────────────────────
            // Surgery
            builder.Entity<SurgicalCase>()
                .HasOne(s => s.Patient).WithMany()
                .HasForeignKey(s => s.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SurgicalCase>()
                .HasOne(s => s.OperatingRoom).WithMany(r => r.Cases)
                .HasForeignKey(s => s.OperatingRoomId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SurgicalCaseItem>()
                .HasOne(i => i.SurgicalCase).WithMany(s => s.Items)
                .HasForeignKey(i => i.SurgicalCaseId).OnDelete(DeleteBehavior.Cascade);

            // Pharmacy
            builder.Entity<Prescription>()
                .HasOne(r => r.Patient).WithMany()
                .HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);

            // PMS
            builder.Entity<PatientIntakeForm>()
                .HasOne(f => f.Patient).WithMany()
                .HasForeignKey(f => f.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<WaitlistEntry>()
                .HasOne(w => w.Patient).WithMany()
                .HasForeignKey(w => w.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SMSReminder>()
                .HasOne(s => s.Patient).WithMany()
                .HasForeignKey(s => s.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<QueueEntry>()
                .HasOne(q => q.Patient).WithMany()
                .HasForeignKey(q => q.PatientId).OnDelete(DeleteBehavior.Restrict);

            // Telemedicine
            builder.Entity<TelemedicineSession>()
                .HasOne(s => s.Patient).WithMany()
                .HasForeignKey(s => s.PatientId).OnDelete(DeleteBehavior.Restrict);

            // Portal
            builder.Entity<PatientPortalAccount>()
                .HasOne(a => a.Patient).WithMany()
                .HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PatientPortalAccount>()
                .HasIndex(a => a.PatientId).IsUnique();
            builder.Entity<SecureMessage>()
                .HasOne(m => m.Patient).WithMany()
                .HasForeignKey(m => m.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PatientSelfScheduleRequest>()
                .HasOne(r => r.Patient).WithMany()
                .HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);

            // Optical / Retail
            builder.Entity<OpticalOrder>()
                .HasOne(o => o.Patient).WithMany()
                .HasForeignKey(o => o.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<OpticalOrderItem>()
                .HasOne(i => i.OpticalOrder).WithMany(o => o.Items)
                .HasForeignKey(i => i.OpticalOrderId).OnDelete(DeleteBehavior.Cascade);
            builder.Entity<POSTransaction>()
                .HasOne(t => t.Patient).WithMany()
                .HasForeignKey(t => t.PatientId).OnDelete(DeleteBehavior.Restrict);

            // Diagnostics
            builder.Entity<DiagnosticOrder>()
                .HasOne(o => o.Patient).WithMany()
                .HasForeignKey(o => o.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<DiagnosticOrder>()
                .HasOne(o => o.Result).WithOne(r => r.Order)
                .HasForeignKey<DiagnosticResult>(r => r.DiagnosticOrderId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            builder.Entity<DiagnosticResult>()
                .HasOne(r => r.Patient).WithMany()
                .HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);

            // CDSS
            builder.Entity<ClinicalAlert>()
                .HasOne(a => a.Patient).WithMany()
                .HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);

            // RCM
            builder.Entity<EligibilityCheck>()
                .HasOne(e => e.Patient).WithMany()
                .HasForeignKey(e => e.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PriorAuthRequest>()
                .HasOne(r => r.Patient).WithMany()
                .HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<MedicalCodingSuggestion>()
                .HasOne(s => s.ClinicalNote).WithMany()
                .HasForeignKey(s => s.ClinicalNoteId).OnDelete(DeleteBehavior.Cascade);
        }

        public override Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            foreach (var entry in ChangeTracker.Entries<BaseEntity>()
                .Where(e => e.State == EntityState.Modified))
            {
                entry.Entity.UpdatedAt = DateTime.UtcNow;
            }
            return base.SaveChangesAsync(ct);
        }
    }
}

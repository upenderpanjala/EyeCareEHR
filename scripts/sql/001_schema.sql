-- ══════════════════════════════════════════════════════════════════════
--  EyeCare EHR — SQL Server Schema
--  Run this ONLY if you are NOT using EF Core migrations.
--  For EF migrations: dotnet ef database update
-- ══════════════════════════════════════════════════════════════════════
USE EyeCareEHR;
GO

-- Identity tables are created by EF Core / ASP.NET Identity.
-- Run "dotnet ef database update" to apply all migrations first.
-- This script adds ophthalmology-specific indexes after EF migration.

-- ── Patient search indexes ─────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Patients_MRN')
    CREATE UNIQUE INDEX IX_Patients_MRN     ON dbo.Patients (MRN);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Patients_PracticeId')
    CREATE INDEX IX_Patients_PracticeId     ON dbo.Patients (PracticeId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Patients_LastFirst')
    CREATE INDEX IX_Patients_LastFirst      ON dbo.Patients (LastName, FirstName);

-- ── Appointment indexes ────────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Appointments_ProvDate')
    CREATE INDEX IX_Appointments_ProvDate   ON dbo.Appointments (ProviderId, ScheduledStart);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Appointments_Status')
    CREATE INDEX IX_Appointments_Status     ON dbo.Appointments (Status);

-- ── ClinicalNote indexes ───────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_ClinicalNotes_PatDate')
    CREATE INDEX IX_ClinicalNotes_PatDate   ON dbo.ClinicalNotes (PatientId, EncounterDate DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_ClinicalNotes_Status')
    CREATE INDEX IX_ClinicalNotes_Status    ON dbo.ClinicalNotes (Status);

-- ── Claim indexes ──────────────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Claims_Status')
    CREATE INDEX IX_Claims_Status           ON dbo.Claims (Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Claims_PatientId')
    CREATE INDEX IX_Claims_PatientId        ON dbo.Claims (PatientId);

-- ── Imaging indexes ────────────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_RetinalImages_PatType')
    CREATE INDEX IX_RetinalImages_PatType   ON dbo.RetinalImages (PatientId, ImageType, CapturedAt DESC);

-- ── AuditLog indexes ───────────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_AuditLogs_UserId')
    CREATE INDEX IX_AuditLogs_UserId        ON dbo.AuditLogs (UserId, Timestamp DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_AuditLogs_PHI')
    CREATE INDEX IX_AuditLogs_PHI           ON dbo.AuditLogs (IsPhiAccess, Timestamp DESC);

-- ── HL7 indexes ────────────────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_HL7Messages_Status')
    CREATE INDEX IX_HL7Messages_Status      ON dbo.HL7Messages (Status, ReceivedAt DESC);

PRINT 'EyeCare EHR indexes created successfully.';
GO

-- ── Enterprise Module Indexes ──────────────────────────────────────────────
-- Surgery
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_SurgicalCases_Date')
    CREATE INDEX IX_SurgicalCases_Date     ON dbo.SurgicalCases (PracticeId, ScheduledDate);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_SurgicalCases_Patient')
    CREATE INDEX IX_SurgicalCases_Patient  ON dbo.SurgicalCases (PatientId);

-- Prescriptions
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Prescriptions_Patient')
    CREATE INDEX IX_Prescriptions_Patient  ON dbo.Prescriptions (PatientId, Status);

-- Queue
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_QueueEntries_Location')
    CREATE INDEX IX_QueueEntries_Location  ON dbo.QueueEntries (LocationId, Stage, Status);

-- Diagnostics
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_DiagnosticResults_Patient')
    CREATE INDEX IX_DiagnosticResults_Patient ON dbo.DiagnosticResults (PatientId, EquipmentType, PerformedAt DESC);

-- CDSS Alerts
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_ClinicalAlerts_Active')
    CREATE INDEX IX_ClinicalAlerts_Active  ON dbo.ClinicalAlerts (IsAcknowledged, IsOverridden, CreatedAt DESC);

-- Inventory
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_InventoryItems_Stock')
    CREATE INDEX IX_InventoryItems_Stock   ON dbo.InventoryItems (PracticeId, QuantityOnHand);

-- Portal Messages
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_SecureMessages_Patient')
    CREATE INDEX IX_SecureMessages_Patient ON dbo.SecureMessages (PatientId, Status);

-- Eligibility
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_EligibilityChecks_Insurance')
    CREATE INDEX IX_EligibilityChecks_Insurance ON dbo.EligibilityChecks (PatientInsuranceId, RequestedAt DESC);

PRINT 'Enterprise module indexes created.';
GO

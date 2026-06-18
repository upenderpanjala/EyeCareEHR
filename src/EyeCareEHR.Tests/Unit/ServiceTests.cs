using Xunit;
using Moq;
using Microsoft.EntityFrameworkCore;
using EyeCareEHR.Core.Entities;
using EyeCareEHR.Infrastructure.Data;
using EyeCareEHR.Infrastructure.Services;

namespace EyeCareEHR.Tests.Unit
{
    public static class DbHelper
    {
        public static EyeCareDbContext CreateDb() =>
            new(new DbContextOptionsBuilder<EyeCareDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options);
    }

    public class PatientServiceTests
    {
        [Fact]
        public async Task CreatePatient_AssignsId()
        {
            using var db = DbHelper.CreateDb();
            var svc = new PatientService(db);
            var p = new Patient { FirstName="John", LastName="Doe", DateOfBirth=new DateTime(1980,1,1), Gender="Male", MRN="T-001", PracticeId=Guid.NewGuid() };
            var created = await svc.CreateAsync(p);
            Assert.NotEqual(Guid.Empty, created.Id);
        }

        [Fact]
        public async Task SearchPatients_FindsByLastName()
        {
            using var db = DbHelper.CreateDb();
            var pid = Guid.NewGuid();
            db.Patients.AddRange(
                new Patient { FirstName="Alice", LastName="Smith", DateOfBirth=DateTime.Now.AddYears(-30), Gender="Female", MRN="T-001", PracticeId=pid },
                new Patient { FirstName="Bob",   LastName="Jones", DateOfBirth=DateTime.Now.AddYears(-40), Gender="Male",   MRN="T-002", PracticeId=pid }
            );
            await db.SaveChangesAsync();
            var svc = new PatientService(db);
            var r = await svc.SearchAsync("smith");
            Assert.Single(r);
            Assert.Equal("Alice", r[0].FirstName);
        }

        [Fact]
        public async Task GetByMRN_ReturnsCorrectPatient()
        {
            using var db = DbHelper.CreateDb();
            db.Patients.Add(new Patient { FirstName="Test", LastName="Patient", DateOfBirth=DateTime.Now.AddYears(-25), Gender="Male", MRN="VC-99999", PracticeId=Guid.NewGuid() });
            await db.SaveChangesAsync();
            var svc = new PatientService(db);
            var p = await svc.GetByMRNAsync("VC-99999");
            Assert.NotNull(p);
            Assert.Equal("VC-99999", p.MRN);
        }

        [Fact]
        public async Task SoftDelete_SetsIsDeletedTrue()
        {
            using var db = DbHelper.CreateDb();
            var id = Guid.NewGuid();
            db.Patients.Add(new Patient { Id=id, FirstName="Del", LastName="Me", DateOfBirth=DateTime.Now.AddYears(-20), Gender="Female", MRN="T-DEL", PracticeId=Guid.NewGuid() });
            await db.SaveChangesAsync();
            var svc = new PatientService(db);
            var ok = await svc.SoftDeleteAsync(id);
            var p  = await db.Patients.FindAsync(id);
            Assert.True(ok);
            Assert.False(p!.IsActive);
            Assert.True(p.IsDeleted);
        }

        [Fact]
        public async Task GenerateMRN_IsUnique()
        {
            using var db = DbHelper.CreateDb();
            var pid = Guid.NewGuid();
            var svc = new PatientService(db);
            var mrn1 = await svc.GenerateMRNAsync(pid);
            db.Patients.Add(new Patient { FirstName="A", LastName="B", DateOfBirth=DateTime.Now, Gender="Male", MRN=mrn1, PracticeId=pid });
            await db.SaveChangesAsync();
            var mrn2 = await svc.GenerateMRNAsync(pid);
            Assert.NotEqual(mrn1, mrn2);
        }
    }

    public class AppointmentServiceTests
    {
        [Fact]
        public async Task HasConflict_NoAppointments_ReturnsFalse()
        {
            using var db = DbHelper.CreateDb();
            var mock = new Mock<INotificationService>();
            var svc  = new AppointmentService(db, mock.Object);
            var has  = await svc.HasConflictAsync("prov1", DateTime.Today.AddHours(10), DateTime.Today.AddHours(10).AddMinutes(20));
            Assert.False(has);
        }

        [Fact]
        public async Task HasConflict_OverlappingAppointment_ReturnsTrue()
        {
            using var db = DbHelper.CreateDb();
            db.Appointments.Add(new Appointment
            {
                ProviderId = "prov1", LocationId = Guid.NewGuid(), PatientId = Guid.NewGuid(),
                AppointmentType = "Exam",
                ScheduledStart = DateTime.Today.AddHours(9), ScheduledEnd = DateTime.Today.AddHours(9).AddMinutes(30),
                Status = "Scheduled"
            });
            await db.SaveChangesAsync();
            var mock = new Mock<INotificationService>();
            var svc  = new AppointmentService(db, mock.Object);
            var has  = await svc.HasConflictAsync("prov1", DateTime.Today.AddHours(9).AddMinutes(15), DateTime.Today.AddHours(9).AddMinutes(45));
            Assert.True(has);
        }

        [Fact]
        public async Task UpdateStatus_Arrived_SetsActualStart()
        {
            using var db = DbHelper.CreateDb();
            var id = Guid.NewGuid();
            db.Appointments.Add(new Appointment
            {
                Id = id, ProviderId = "p1", LocationId = Guid.NewGuid(), PatientId = Guid.NewGuid(),
                AppointmentType = "Exam",
                ScheduledStart = DateTime.Today.AddHours(10), ScheduledEnd = DateTime.Today.AddHours(10).AddMinutes(20),
                Status = "Scheduled"
            });
            await db.SaveChangesAsync();
            var mock = new Mock<INotificationService>();
            var svc  = new AppointmentService(db, mock.Object);
            var a    = await svc.UpdateStatusAsync(id, "Arrived");
            Assert.Equal("Arrived", a.Status);
            Assert.NotNull(a.ActualStart);
        }
    }

    public class ClinicalNoteServiceTests
    {
        [Fact]
        public async Task CreateNote_HasDraftStatus()
        {
            using var db = DbHelper.CreateDb();
            var ai   = new Mock<IAIService>();
            var svc  = new ClinicalNoteService(db, ai.Object);
            var note = await svc.CreateAsync(new ClinicalNote
            {
                PatientId = Guid.NewGuid(), AppointmentId = Guid.NewGuid(),
                ProviderId = "p1", NoteType = "Comprehensive", EncounterDate = DateTime.Today
            });
            Assert.Equal("Draft", note.Status);
            Assert.NotEqual(Guid.Empty, note.Id);
        }

        [Fact]
        public async Task SignNote_SetsSignedStatusAndTimestamp()
        {
            using var db = DbHelper.CreateDb();
            var id = Guid.NewGuid();
            db.ClinicalNotes.Add(new ClinicalNote
            {
                Id = id, PatientId = Guid.NewGuid(), AppointmentId = Guid.NewGuid(),
                ProviderId = "p1", NoteType = "Comprehensive", EncounterDate = DateTime.Today, Status = "Draft"
            });
            await db.SaveChangesAsync();
            var ai  = new Mock<IAIService>();
            var svc = new ClinicalNoteService(db, ai.Object);
            var n   = await svc.SignAsync(id, "Dr. Johnson");
            Assert.Equal("Signed", n.Status);
            Assert.Equal("Dr. Johnson", n.SignedBy);
            Assert.NotNull(n.SignedAt);
        }
    }

    public class BillingServiceTests
    {
        [Fact]
        public async Task SubmitClaim_ChangesDraftToSubmitted()
        {
            using var db = DbHelper.CreateDb();
            var encId = Guid.NewGuid();
            db.Encounters.Add(new Encounter
            {
                Id = encId, PatientId = Guid.NewGuid(), AppointmentId = Guid.NewGuid(),
                ProviderId = "p1", LocationId = Guid.NewGuid(), EncounterDate = DateTime.Today
            });
            await db.SaveChangesAsync();

            var svc   = new BillingService(db);
            var claim = await svc.CreateClaimAsync(encId);
            Assert.Equal("Draft", claim.Status);

            var ok = await svc.SubmitClaimAsync(claim.Id);
            var updated = await db.Claims.FindAsync(claim.Id);
            Assert.True(ok);
            Assert.Equal("Submitted", updated!.Status);
            Assert.NotNull(updated.SubmittedAt);
        }
    }
}

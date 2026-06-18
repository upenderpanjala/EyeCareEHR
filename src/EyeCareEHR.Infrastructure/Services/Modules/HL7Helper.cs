using System.Text;

namespace EyeCareEHR.Infrastructure.Services.Modules
{
    /// <summary>
    /// Real HL7 v2.5 pipe-delimited message builder and parser.
    /// Field separator: |  Component: ^  Repetition: ~  Escape: \  Subcomponent: &
    /// </summary>
    public static class HL7Helper
    {
        const char FS = '|';  // field separator
        const char CS = '^';  // component separator
        const string ENCODING_CHARS = "^~\\&";

        // ── BUILD: ADT^A04 (Patient Registration) ──────────────────────────
        public static string BuildADT_A04(EyeCareEHR.Core.Entities.Patient p, string sendingApp, string sendingFacility, string controlId)
        {
            var now = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            var sb = new StringBuilder();
            // MSH — Message Header
            sb.Append($"MSH{FS}{ENCODING_CHARS}{FS}{sendingApp}{FS}{sendingFacility}{FS}RECEIVING_APP{FS}RECEIVING_FACILITY{FS}{now}{FS}{FS}ADT^A04^ADT_A01{FS}{controlId}{FS}P{FS}2.5\r");
            // EVN — Event Type
            sb.Append($"EVN{FS}A04{FS}{now}\r");
            // PID — Patient Identification
            var dob = p.DateOfBirth.ToString("yyyyMMdd");
            var sex = p.Gender?.Substring(0,1).ToUpper() ?? "U";
            sb.Append($"PID{FS}1{FS}{p.MRN}{FS}{p.MRN}^^^VCEHR^MR{FS}{FS}{p.LastName}^{p.FirstName}^{p.MiddleName}{FS}{FS}{dob}{FS}{sex}{FS}{FS}{FS}{p.Address1}^^{p.City}^{p.State}^{p.ZipCode}{FS}{FS}{p.Phone}{FS}{FS}{FS}{FS}{FS}{p.Id}\r");
            // PV1 — Patient Visit
            sb.Append($"PV1{FS}1{FS}O{FS}EYE-CLINIC^^^VCEHR\r");
            return sb.ToString();
        }

        // ── BUILD: SIU^S12 (Appointment Scheduled) ─────────────────────────
        public static string BuildSIU_S12(EyeCareEHR.Core.Entities.Appointment a, EyeCareEHR.Core.Entities.Patient p, string sendingApp, string sendingFacility, string controlId)
        {
            var now   = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            var start = a.ScheduledStart.ToString("yyyyMMddHHmm");
            var end   = a.ScheduledEnd.ToString("yyyyMMddHHmm");
            var sb = new StringBuilder();
            sb.Append($"MSH{FS}{ENCODING_CHARS}{FS}{sendingApp}{FS}{sendingFacility}{FS}RECEIVING_APP{FS}RECEIVING_FACILITY{FS}{now}{FS}{FS}SIU^S12^SIU_S12{FS}{controlId}{FS}P{FS}2.5\r");
            sb.Append($"SCH{FS}{a.Id}{FS}{FS}{FS}{FS}{a.AppointmentType}{FS}{FS}{FS}{FS}{FS}{FS}{FS}{FS}{start}^{end}\r");
            sb.Append($"PID{FS}1{FS}{p.MRN}{FS}{p.MRN}^^^VCEHR^MR{FS}{FS}{p.LastName}^{p.FirstName}{FS}{FS}{p.DateOfBirth:yyyyMMdd}{FS}{p.Gender?.Substring(0,1).ToUpper()}\r");
            sb.Append($"AIS{FS}1{FS}{FS}{a.AppointmentType}{FS}{start}\r");
            return sb.ToString();
        }

        // ── BUILD: ORM^O01 (Order Message — diagnostic / pharmacy) ─────────
        public static string BuildORM_O01(string orderControlId, EyeCareEHR.Core.Entities.Patient p, string orderCode, string orderDescription, string sendingApp, string sendingFacility, string controlId)
        {
            var now = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            var sb = new StringBuilder();
            sb.Append($"MSH{FS}{ENCODING_CHARS}{FS}{sendingApp}{FS}{sendingFacility}{FS}RECEIVING_APP{FS}RECEIVING_FACILITY{FS}{now}{FS}{FS}ORM^O01^ORM_O01{FS}{controlId}{FS}P{FS}2.5\r");
            sb.Append($"PID{FS}1{FS}{p.MRN}{FS}{p.MRN}^^^VCEHR^MR{FS}{FS}{p.LastName}^{p.FirstName}{FS}{FS}{p.DateOfBirth:yyyyMMdd}{FS}{p.Gender?.Substring(0,1).ToUpper()}\r");
            sb.Append($"ORC{FS}NW{FS}{orderControlId}{FS}{FS}{FS}{FS}{FS}{FS}{FS}{now}\r");
            sb.Append($"OBR{FS}1{FS}{orderControlId}{FS}{FS}{orderCode}^{orderDescription}{FS}{FS}{FS}{now}\r");
            return sb.ToString();
        }

        // ── BUILD: ORU^R01 (Observation Result — labs/diagnostics) ─────────
        public static string BuildORU_R01(EyeCareEHR.Core.Entities.Patient p, string testCode, string testName,
            string resultValue, string units, string normalRange, string abnormalFlag, string sendingApp, string sendingFacility, string controlId)
        {
            var now = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            var sb = new StringBuilder();
            sb.Append($"MSH{FS}{ENCODING_CHARS}{FS}{sendingApp}{FS}{sendingFacility}{FS}RECEIVING_APP{FS}RECEIVING_FACILITY{FS}{now}{FS}{FS}ORU^R01^ORU_R01{FS}{controlId}{FS}P{FS}2.5\r");
            sb.Append($"PID{FS}1{FS}{p.MRN}{FS}{p.MRN}^^^VCEHR^MR{FS}{FS}{p.LastName}^{p.FirstName}{FS}{FS}{p.DateOfBirth:yyyyMMdd}{FS}{p.Gender?.Substring(0,1).ToUpper()}\r");
            sb.Append($"OBR{FS}1{FS}{FS}{FS}{testCode}^{testName}{FS}{FS}{FS}{now}{FS}{FS}{FS}{FS}{FS}{FS}{FS}{FS}{FS}{FS}{FS}{FS}F\r");
            sb.Append($"OBX{FS}1{FS}NM{FS}{testCode}^{testName}{FS}{FS}{resultValue}{FS}{units}{FS}{normalRange}{FS}{abnormalFlag}{FS}{FS}F{FS}{FS}{now}\r");
            return sb.ToString();
        }

        // ── PARSE: Generic inbound HL7 v2.x message ────────────────────────
        public class ParsedHL7
        {
            public string MessageType   { get; set; } = "";
            public string EventCode     { get; set; } = "";
            public string ControlId     { get; set; } = "";
            public string SendingApp    { get; set; } = "";
            public string SendingFacility { get; set; } = "";
            public string? PatientMRN   { get; set; }
            public string? PatientLastName  { get; set; }
            public string? PatientFirstName { get; set; }
            public string? PatientDOB   { get; set; }
            public string? PatientSex   { get; set; }
            public Dictionary<string, List<string[]>> Segments { get; set; } = new();
        }

        public static ParsedHL7 Parse(string raw)
        {
            var result = new ParsedHL7();
            // HL7 uses \r segment separators (sometimes \r\n or \n in transit)
            var lines = raw.Replace("\r\n", "\r").Replace("\n", "\r").Split('\r', StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                if (line.Length < 3) continue;
                var segName = line.Substring(0, 3);
                var fields  = line.Split(FS);
                if (!result.Segments.ContainsKey(segName)) result.Segments[segName] = new();
                result.Segments[segName].Add(fields);

                switch (segName)
                {
                    case "MSH":
                        // MSH-9 = message type (field index 8, since MSH-1 is the separator itself)
                        if (fields.Length > 8)
                        {
                            var msgType = fields[8].Split(CS);
                            result.MessageType = msgType.Length > 0 ? msgType[0] : "";
                            result.EventCode   = msgType.Length > 1 ? msgType[1] : "";
                        }
                        if (fields.Length > 9)  result.ControlId      = fields[9];
                        if (fields.Length > 2)  result.SendingApp     = fields[2];
                        if (fields.Length > 3)  result.SendingFacility= fields[3];
                        break;

                    case "PID":
                        // PID-3 = patient identifier list, PID-5 = patient name, PID-7 = DOB, PID-8 = sex
                        if (fields.Length > 3)
                        {
                            var idList = fields[3].Split(CS);
                            result.PatientMRN = idList.Length > 0 ? idList[0] : null;
                        }
                        if (fields.Length > 5)
                        {
                            var name = fields[5].Split(CS);
                            result.PatientLastName  = name.Length > 0 ? name[0] : null;
                            result.PatientFirstName = name.Length > 1 ? name[1] : null;
                        }
                        if (fields.Length > 7) result.PatientDOB = fields[7];
                        if (fields.Length > 8) result.PatientSex = fields[8];
                        break;
                }
            }
            return result;
        }

        /// <summary>Get a specific field from the first occurrence of a segment. 1-indexed per HL7 convention.</summary>
        public static string? GetField(ParsedHL7 msg, string segment, int fieldIndex)
        {
            if (!msg.Segments.TryGetValue(segment, out var occurrences) || occurrences.Count == 0) return null;
            var fields = occurrences[0];
            return fieldIndex < fields.Length ? fields[fieldIndex] : null;
        }
    }
}

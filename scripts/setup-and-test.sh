#!/usr/bin/env bash
###############################################################################
# VisionCare EHR — Full build + database setup + smoke-test automation
# (Linux / macOS — bash + curl + jq)
#
# Usage:
#   ./setup-and-test.sh [BASE_URL] [CONNECTION_STRING]
#
#   BASE_URL            Default: http://localhost:5050
#   CONNECTION_STRING   sqlcmd connection (optional). If omitted, SQL setup
#                        is skipped (assumes DB already provisioned).
#
# Env vars:
#   SKIP_BUILD=1   Skip dotnet restore/build
#   SKIP_SQL=1     Skip running 001-004 SQL scripts
#
# Requires: dotnet SDK 8, curl, jq, (optional) sqlcmd for the DB step
###############################################################################
set -uo pipefail

BASE_URL="${1:-http://localhost:5050}"
CONN_STR="${2:-}"
PASSWORD='EyeCare@2024!'

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(dirname "$SCRIPT_DIR")"
WEB_PROJECT="$REPO_ROOT/src/EyeCareEHR.Web/EyeCareEHR.Web.csproj"
SQL_DIR="$REPO_ROOT/.."

COOKIES_DIR="$(mktemp -d)"
PASS=0
FAIL=0

green() { printf "\033[32m%s\033[0m\n" "$1"; }
red()   { printf "\033[31m%s\033[0m\n" "$1"; }
cyan()  { printf "\033[36m%s\033[0m\n" "$1"; }

result() {
  local section="$1" name="$2" ok="$3" detail="${4:-}"
  if [ "$ok" = "1" ]; then
    PASS=$((PASS+1)); green "  [PASS] [$section] $name — $detail"
  else
    FAIL=$((FAIL+1)); red   "  [FAIL] [$section] $name — $detail"
  fi
}

###############################################################################
cyan "=== STEP 1: Build ==="
if [ "${SKIP_BUILD:-0}" != "1" ]; then
  dotnet restore "$WEB_PROJECT" && \
  dotnet build "$WEB_PROJECT" -c Release --no-restore
  if [ $? -eq 0 ]; then result "Build" "dotnet build" 1 "Build succeeded"
  else result "Build" "dotnet build" 0 "Build failed"; exit 1; fi
else
  echo "  (skipped)"
fi

###############################################################################
cyan "=== STEP 2: Database setup ==="
if [ -n "$CONN_STR" ] && [ "${SKIP_SQL:-0}" != "1" ] && command -v sqlcmd >/dev/null 2>&1; then
  for f in 001_create_tables.sql 002_seed_data.sql 003_migration.sql 004_sample_data.sql; do
    path="$SQL_DIR/$f"
    if [ -f "$path" ]; then
      echo "  Running $f ..."
      if sqlcmd -S "$CONN_STR" -d EyeCareEHR -i "$path" -b >/dev/null 2>&1; then
        result "Database" "$f" 1 "Executed"
      else
        result "Database" "$f" 0 "sqlcmd error"
      fi
    else
      echo "  (not found, skipping) $f"
    fi
  done
else
  echo "  (skipped — pass a connection string + install sqlcmd to run SQL setup)"
fi

###############################################################################
cyan "=== STEP 3: Start application ==="
dotnet run --project "$WEB_PROJECT" --urls "$BASE_URL" --no-build > /tmp/eyecareehr.log 2>&1 &
APP_PID=$!
echo "  Started app (pid $APP_PID), waiting for $BASE_URL/Auth/Login ..."

READY=0
for i in $(seq 1 30); do
  sleep 2
  CODE=$(curl -s -o /dev/null -w "%{http_code}" "$BASE_URL/Auth/Login" || echo 0)
  if [ "$CODE" = "200" ]; then READY=1; break; fi
done

if [ "$READY" != "1" ]; then
  result "Startup" "App responding" 0 "No response after 60s — see /tmp/eyecareehr.log"
  kill "$APP_PID" 2>/dev/null
  exit 1
fi
result "Startup" "App responding" 1 "$BASE_URL/Auth/Login returned 200"

###############################################################################
# helper: login as a user, store cookie jar named after the role
login() {
  local role="$1" email="$2" jar="$COOKIES_DIR/$role.jar"
  local login_page token

  login_page=$(curl -s -c "$jar" "$BASE_URL/Auth/Login")
  token=$(echo "$login_page" | grep -oP '(?<=name="__RequestVerificationToken" type="hidden" value=")[^"]+' | head -1)

  local final_url
  final_url=$(curl -s -b "$jar" -c "$jar" -o /dev/null -w "%{url_effective}" \
    --data-urlencode "Email=$email" \
    --data-urlencode "Password=$PASSWORD" \
    --data-urlencode "__RequestVerificationToken=$token" \
    -L "$BASE_URL/Auth/Login")

  if [[ "$final_url" != *"/Auth/Login"* ]]; then
    result "$role" "Login" 1 "Redirected to $final_url"
    return 0
  else
    result "$role" "Login" 0 "Stayed on login page"
    return 1
  fi
}

# helper: GET a path with a role's cookie jar, return HTTP code
hit() {
  local role="$1" path="$2"
  curl -s -o /dev/null -w "%{http_code}" -b "$COOKIES_DIR/$role.jar" "$BASE_URL$path"
}

###############################################################################
cyan "=== STEP 4: Role-based login + module smoke tests ==="

declare -A ROLE_EMAIL=(
  [SuperAdmin]="admin@visioncareehr.com"
  [PracticeAdmin]="practiceadmin@visioncareehr.com"
  [Ophthalmologist]="dr.johnson@visioncareehr.com"
  [RetinaSpecialist]="dr.chen@visioncareehr.com"
  [PediatricSpecialist]="dr.patel@visioncareehr.com"
  [Optometrist]="dr.kim@visioncareehr.com"
  [Technician]="tech@visioncareehr.com"
  [FrontDesk]="frontdesk@visioncareehr.com"
  [BillingStaff]="billing@visioncareehr.com"
)

declare -A ROLE_PAGES=(
  [SuperAdmin]="/Dashboard /Admin /Admin/Staff /Admin/AuditLog /Admin/Integration /Admin/Reports"
  [PracticeAdmin]="/Dashboard /Admin /Admin/Staff /Admin/Reports"
  [Ophthalmologist]="/Dashboard /Patient /PatientVisit /Appointment/Calendar /Imaging /Pharmacy /Surgery /CDSS/Alerts /Telemedicine"
  [RetinaSpecialist]="/Dashboard /Imaging /CDSS/Alerts"
  [PediatricSpecialist]="/Dashboard /Patient /Appointment/Create"
  [Optometrist]="/Dashboard /Pharmacy /Optical"
  [Technician]="/Dashboard /Diagnostics/Equipment /Imaging"
  [FrontDesk]="/Dashboard /Patient /Appointment/Calendar /PMS/Queue /PMS/Waitlist /Optical"
  [BillingStaff]="/Dashboard /Billing/Claims /Billing/AgingReport /Billing/Denials /RCM/PriorAuths"
)

for role in "${!ROLE_EMAIL[@]}"; do
  echo ""
  cyan "--- $role (${ROLE_EMAIL[$role]}) ---"
  if login "$role" "${ROLE_EMAIL[$role]}"; then
    for page in ${ROLE_PAGES[$role]}; do
      code=$(hit "$role" "$page")
      if [ "$code" = "200" ] || [ "$code" = "302" ]; then
        result "$role" "$page" 1 "HTTP $code"
      else
        result "$role" "$page" 0 "HTTP $code"
      fi
    done
  fi
done

###############################################################################
cyan "=== STEP 5: CRUD / feature smoke tests (as Ophthalmologist) ==="
DOC_JAR="$COOKIES_DIR/Ophthalmologist.jar"

# Patient search
SEARCH_JSON=$(curl -s -b "$DOC_JAR" "$BASE_URL/Patient/Search?q=a")
COUNT=$(echo "$SEARCH_JSON" | jq 'length' 2>/dev/null || echo -1)
if [ "$COUNT" -ge 0 ] 2>/dev/null; then
  result "CRUD" "Patient/Search?q=a" 1 "$COUNT result(s)"
else
  result "CRUD" "Patient/Search?q=a" 0 "Invalid JSON response"
fi

PATIENT_ID=$(echo "$SEARCH_JSON" | jq -r '.[0].id' 2>/dev/null)

if [ -n "$PATIENT_ID" ] && [ "$PATIENT_ID" != "null" ]; then
  result "CRUD" "Resolved test PatientId" 1 "$PATIENT_ID"

  for path in \
    "/PatientDashboard/Index/$PATIENT_ID" \
    "/Patient/Details/$PATIENT_ID" \
    "/Patient/Edit/$PATIENT_ID" \
    "/Patient/DocCenter?patientId=$PATIENT_ID" \
    "/Pharmacy/PatientMeds?patientId=$PATIENT_ID" \
    "/Diagnostics/PatientResults?patientId=$PATIENT_ID" \
    "/Exam/SingleScreen?patientId=$PATIENT_ID&appointmentId=00000000-0000-0000-0000-000000000000"
  do
    code=$(hit "Ophthalmologist" "$path")
    [ "$code" = "200" ] && result "CRUD" "$path" 1 "HTTP $code" || result "CRUD" "$path" 0 "HTTP $code"
  done

  # FHIR R4 endpoints
  for fhir in \
    "/fhir/r4/Patient/$PATIENT_ID" \
    "/fhir/r4/Condition?patient=$PATIENT_ID" \
    "/fhir/r4/MedicationRequest?patient=$PATIENT_ID" \
    "/fhir/r4/Observation?patient=$PATIENT_ID" \
    "/fhir/r4/DiagnosticReport?patient=$PATIENT_ID"
  do
    code=$(hit "Ophthalmologist" "$fhir")
    [ "$code" = "200" ] && result "FHIR" "$fhir" 1 "HTTP $code" || result "FHIR" "$fhir" 0 "HTTP $code"
  done
else
  result "CRUD" "Resolved test PatientId" 0 "No patients found — did you run 004_sample_data.sql?"
fi

###############################################################################
cyan "=== STEP 6: HL7 inbound endpoint ==="
HL7_MSG=$(printf 'MSH|^~\\&|TESTLAB|TESTFAC|VisionCareEHR|VC_PRACTICE_001|20260101120000||ORU^R01|MSG00001|P|2.5\rPID|1|VC-000010|VC-000010^^^VCEHR^MR|||Wilson^James||19680322|M\rOBR|1|||VF^Visual Field||20260101120000\rOBX|1|NM|VF^Visual Field||24.1|dB|||N|||F\r')

HL7_RESP=$(curl -s -X POST "$BASE_URL/api/hl7/inbound" -H "Content-Type: text/plain" --data-binary "$HL7_MSG")
if echo "$HL7_RESP" | grep -q "MSA|AA"; then
  result "HL7" "POST /api/hl7/inbound" 1 "ACK received: $(echo "$HL7_RESP" | tr '\r' ' ' | head -c 60)..."
else
  result "HL7" "POST /api/hl7/inbound" 0 "No ACK: $(echo "$HL7_RESP" | head -c 80)"
fi

###############################################################################
cyan "=== STEP 7: Logout ==="
DASH=$(curl -s -b "$DOC_JAR" -c "$DOC_JAR" "$BASE_URL/Dashboard")
LOGOUT_TOKEN=$(echo "$DASH" | grep -oP '(?<=name="__RequestVerificationToken" type="hidden" value=")[^"]+' | head -1)
LOGOUT_URL=$(curl -s -b "$DOC_JAR" -c "$DOC_JAR" -o /dev/null -w "%{url_effective}" \
  --data-urlencode "__RequestVerificationToken=$LOGOUT_TOKEN" -L "$BASE_URL/Auth/Logout")
if [[ "$LOGOUT_URL" == *"Login"* ]]; then
  result "Auth" "Logout" 1 "Redirected to $LOGOUT_URL"
else
  result "Auth" "Logout" 0 "Did not redirect to login ($LOGOUT_URL)"
fi

###############################################################################
cyan "=== Stopping application ==="
kill "$APP_PID" 2>/dev/null
wait "$APP_PID" 2>/dev/null
rm -rf "$COOKIES_DIR"

###############################################################################
cyan "=== SUMMARY ==="
TOTAL=$((PASS+FAIL))
echo ""
echo "Total: $TOTAL   Passed: $PASS   Failed: $FAIL"
if [ "$FAIL" -gt 0 ]; then red "RESULT: FAIL"; exit 1; else green "RESULT: PASS"; exit 0; fi

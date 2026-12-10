$ErrorActionPreference = 'Stop'
$Root = $PSScriptRoot
$BackendDir = Join-Path $Root 'backend'
$PublicDir = $Root
$TestDataDir = Join-Path $Root 'data_test_scratch'

if (Test-Path $TestDataDir) { Remove-Item -Recurse -Force $TestDataDir }

$csFiles = @(
    (Join-Path $BackendDir 'Models.cs'),
    (Join-Path $BackendDir 'CryptoEngine.cs'),
    (Join-Path $BackendDir 'PaperEngine.cs'),
    (Join-Path $BackendDir 'ForensicsEngine.cs'),
    (Join-Path $BackendDir 'QuestionSeeder.cs'),
    (Join-Path $BackendDir 'DataStore.cs'),
    (Join-Path $BackendDir 'HttpServer.cs')
)

Add-Type -Path $csFiles -ReferencedAssemblies @('System.Web.Extensions', 'System.Net', 'System.Core')

$ser = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$ser.MaxJsonLength = 134217728

function Assert-True($cond, $msg) {
    if (-not $cond) { throw "ASSERTION FAILED: $msg" }
}

function Invoke-Api($router, $method, $path, $token, $bodyObj) {
    $headers = New-Object 'System.Collections.Generic.Dictionary[string,string]'
    if ($token) { $headers['Authorization'] = "Bearer $token" }
    $body = if ($bodyObj -ne $null) { $ser.Serialize($bodyObj) } else { "" }
    $resp = $router.HandleRequest($method, $path, $headers, $body)
    $text = [System.Text.Encoding]::UTF8.GetString($resp.BodyBytes)
    $data = if ($text) { $ser.DeserializeObject($text) } else { @{} }
    return @{ Status = $resp.StatusCode; Data = $data; Raw = $text }
}

Write-Host "1) Testing GF(256) Shamir's Secret Sharing & AES-256-CBC+HMAC..."
$secret = [GhostPapers.CryptoEngine]::RandomBytes(32)
$shares = [GhostPapers.CryptoEngine]::SplitSecret($secret, 3, 5, "test-sss-seed")
Assert-True ($shares.Count -eq 5) "Expected 5 shares"

$sub1 = New-Object 'System.Collections.Generic.List[GhostPapers.SssShare]'
$sub1.Add($shares[0]); $sub1.Add($shares[2]); $sub1.Add($shares[4])
$rec1 = [GhostPapers.CryptoEngine]::ReconstructSecret($sub1)
Assert-True ([GhostPapers.CryptoEngine]::ConstantTimeEquals($secret, $rec1)) "SSS {1,3,5} reconstruction failed"

$sub2 = New-Object 'System.Collections.Generic.List[GhostPapers.SssShare]'
$sub2.Add($shares[1]); $sub2.Add($shares[3]); $sub2.Add($shares[4])
$rec2 = [GhostPapers.CryptoEngine]::ReconstructSecret($sub2)
Assert-True ([GhostPapers.CryptoEngine]::ConstantTimeEquals($secret, $rec2)) "SSS {2,4,5} reconstruction failed"

$iv = ""; $cipher = ""; $tag = ""
[GhostPapers.CryptoEngine]::EncryptPaper($secret, '{"ok":true,"q":90}', [ref]$iv, [ref]$cipher, [ref]$tag)
$plain = [GhostPapers.CryptoEngine]::DecryptPaper($rec1, $iv, $cipher, $tag)
Assert-True ($plain -eq '{"ok":true,"q":90}') "AES-256 authenticated decrypt failed"
Write-Host "   PASS: GF(256) SSS + AES-256-CBC+HMAC verified."

Write-Host "2) Initializing DataStore (empty organiser start) & creating Git-style exam repos..."
$store = New-Object GhostPapers.DataStore($TestDataDir)
$router = New-Object GhostPapers.ApiRouter($store, $PublicDir)

$orgLogin = Invoke-Api $router 'POST' '/api/auth/login' $null @{ role = 'organiser'; demoQuick = $true }
Assert-True ($orgLogin.Status -eq 200) "Organiser login failed"
$orgTok = $orgLogin.Data.Token

$ovEmpty = Invoke-Api $router 'GET' '/api/overview' $orgTok $null
Assert-True ($ovEmpty.Data.hasRepositories -eq $false) "Expected empty organiser dashboard initially"

$createMain = Invoke-Api $router 'POST' '/api/repos' $orgTok @{
    repoId = 'CORE-2026-MAIN'; name = 'National CS Exam 2026';
    totalCenters = 500; onlineCenters = 400; offlineCenters = 100;
    questionsPerPaper = 90; topicCount = 10; setterCount = 40;
    maxQuestionsPerSetter = 75; maxFromSameSetterInPaper = 6;
    durationMinutes = 120; examAccessCode = 'MAIN2026';
    seedInitialPool = $true; autoGeneratePapers = $true
}
Assert-True ($createMain.Status -eq 201) "Create CORE-2026-MAIN failed: $($createMain.Raw)"

$createSbx = Invoke-Api $router 'POST' '/api/repos' $orgTok @{
    repoId = 'SANDBOX-2026-PRACTICE'; name = 'Authoring Sandbox';
    totalCenters = 20; onlineCenters = 15; offlineCenters = 5;
    questionsPerPaper = 30; topicCount = 5; setterCount = 10;
    maxQuestionsPerSetter = 75; maxFromSameSetterInPaper = 6;
    seedInitialPool = $false; autoGeneratePapers = $false
}
Assert-True ($createSbx.Status -eq 201) "Create SANDBOX-2026-PRACTICE failed"

$ov = Invoke-Api $router 'GET' '/api/overview?repoId=CORE-2026-MAIN' $orgTok $null
Assert-True ($ov.Data.hasRepositories -eq $true) "Expected hasRepositories=true"
Assert-True ($ov.Data.metrics.totalSetters -eq 40) "Expected 40 setters"
Assert-True ($ov.Data.metrics.totalPoolQuestions -eq 3000) "Expected 3000 questions"
Assert-True ($ov.Data.metrics.topicCount -eq 10) "Expected 10 topics"
Assert-True ($ov.Data.metrics.totalCenters -eq 500) "Expected 500 centers"
Assert-True ($ov.Data.metrics.onlineCenters -eq 400) "Expected 400 online centers"
Assert-True ($ov.Data.metrics.offlineCenters -eq 100) "Expected 100 offline centers"
Assert-True ($ov.Data.chainVerification.Valid -eq $true) "Initial commit hash chain invalid"

$diag = $ov.Data.repository.LastGenerationReport.Diagnostics
Assert-True ($diag.Status -eq 'OPTIMAL') "Expected OPTIMAL solver status, got $($diag.Status)"
Assert-True ($diag.TotalCentersGenerated -eq 500) "Expected 500 generated papers"
Assert-True ($diag.ObservedMaxPerSetter -le 6) "Setter cap > 6: $($diag.ObservedMaxPerSetter)"
Assert-True ($diag.MaxOfflinePayloadBytes -le 200) "Offline payload > 200 bytes: $($diag.MaxOfflinePayloadBytes)"
Write-Host "   PASS: Empty boot -> Exam creation (3,000 Qs, 500 centers 400/100), OPTIMAL diagnostics (max/setter=$($diag.ObservedMaxPerSetter), offline=$($diag.MaxOfflinePayloadBytes)B)."

Write-Host "3) Verifying RBAC, Setter 75-cap, Commit Hash Chain, and PR Merge..."
$setLogin = Invoke-Api $router 'POST' '/api/auth/login' $null @{ role = 'setter'; setterId = 'SET-01'; demoQuick = $true }
$setTok = $setLogin.Data.Token

$stuLogin = Invoke-Api $router 'POST' '/api/auth/login' $null @{ role = 'student'; centerId = 'CTR-401'; username = 'STU-40101'; demoQuick = $true }
$stuTok = $stuLogin.Data.Token

$rbac1 = Invoke-Api $router 'POST' '/api/generate' $stuTok @{ repoId = 'CORE-2026-MAIN' }
Assert-True ($rbac1.Status -eq 403) "Student should get 403 on /api/generate"

$capTest = Invoke-Api $router 'POST' '/api/questions' $setTok @{
    repoId = 'CORE-2026-MAIN'; branch = 'draft-bank';
    topic = 'Algorithms & Complexity'; difficulty = 'Medium';
    stem = 'Should fail because SET-01 already has 75 questions in CORE-2026-MAIN';
    options = @('A','B','C','D'); correctOptionIndex = 0
}
Assert-True ($capTest.Status -eq 400) "Expected 75-question setter cap rejection"

$sbxAdd = Invoke-Api $router 'POST' '/api/questions' $setTok @{
    repoId = 'SANDBOX-2026-PRACTICE'; branch = 'draft-bank';
    topic = 'Cryptography & Network Security'; difficulty = 'Hard';
    stem = 'In GF(256) Shamir Secret Sharing with k=3 and n=5, how many shares leak zero bits of the secret?';
    options = @('Up to 2 shares','Exactly 3 shares','4 shares','All 5 shares'); correctOptionIndex = 0;
    commitMessage = 'Add SSS zero-knowledge threshold question'
}
Assert-True ($sbxAdd.Status -eq 201) "Expected 201 on sandbox add, got $($sbxAdd.Status): $($sbxAdd.Raw)"

$prCreate = Invoke-Api $router 'POST' '/api/prs' $setTok @{
    repoId = 'SANDBOX-2026-PRACTICE'; sourceBranch = 'draft-bank'; targetBranch = 'verified-pool';
    title = 'Verify new SSS question'
}
Assert-True ($prCreate.Status -eq 201) "Expected 201 on PR creation"
$prMerge = Invoke-Api $router 'POST' '/api/prs/decide' $orgTok @{ prId = $prCreate.Data.PrId; decision = 'MERGE' }
Assert-True ($prMerge.Status -eq 200 -and $prMerge.Data.Status -eq 'MERGED') "PR merge failed"

$chainCheck = Invoke-Api $router 'GET' '/api/commits/verify' $orgTok $null
Assert-True ($chainCheck.Data.Valid -eq $true) "Commit hash chain failed after edits & PR merge"

# Test bulk question preparation up to 75 per setter (40 x 75 = 3000 capacity)
$prepExam = Invoke-Api $router 'POST' '/api/repos' $orgTok @{
    repoId = 'EMPTY-PREP-2026'; name = 'Setter Prepared Bank';
    totalCenters = 10; onlineCenters = 8; offlineCenters = 2;
    questionsPerPaper = 30; topicCount = 10; setterCount = 40;
    maxQuestionsPerSetter = 75; maxFromSameSetterInPaper = 6;
    seedInitialPool = $false; autoGeneratePapers = $false
}
Assert-True ($prepExam.Status -eq 201) "Failed creating empty-pool 40-setter exam"
$batch75 = @()
for ($qi = 1; $qi -le 75; $qi++) {
    $batch75 += @{
        topic = 'Algorithms & Complexity'; difficulty = 'Medium';
        stem = "Prepared question #$qi verifying time complexity bound O(n log n) under load.";
        options = @('O(n log n)','O(n^2)','O(2^n)','O(1)'); correctOptionIndex = 0
    }
}
$bulkOk = Invoke-Api $router 'POST' '/api/questions/bulk' $setTok @{
    repoId = 'EMPTY-PREP-2026'; branch = 'draft-bank'; questions = $batch75;
    commitMessage = 'Setter 1 prepared 75 questions'
}
Assert-True ($bulkOk.Status -eq 201 -and $bulkOk.Data.addedCount -eq 75 -and $bulkOk.Data.setterUsed -eq 75) "Bulk 75-question import failed: $($bulkOk.Raw)"
$bulkOver = Invoke-Api $router 'POST' '/api/questions/bulk' $setTok @{
    repoId = 'EMPTY-PREP-2026'; branch = 'draft-bank'; questions = @(@{ topic = 'Algorithms & Complexity'; difficulty = 'Easy'; stem = '76th question should fail quota check.'; options = @('A','B','C','D'); correctOptionIndex = 0 })
}
Assert-True ($bulkOver.Status -eq 400) "76th question via bulk import must be rejected (400)"
$delPrep = Invoke-Api $router 'POST' '/api/repos/delete' $orgTok @{ repoId = 'EMPTY-PREP-2026' }
Assert-True ($delPrep.Status -eq 200) "Failed cleanup of EMPTY-PREP-2026"
Write-Host "   PASS: RBAC, 75-cap enforcement, bulk 75-Q setter prep, sandbox commit, PR merge, and hash-chain verification."

Write-Host "4) Testing Trustee Isolation, Blocked Trustee Signup, Organiser Credential Provisioning & 3/5 Unlock on CTR-401..."
$blockedSignup = Invoke-Api $router 'POST' '/api/auth/register' $null @{ role = 'trustee'; username = 'roguekh'; password = 'password123'; displayName = 'Rogue'; centerId = 'CTR-401' }
Assert-True ($blockedSignup.Status -eq 403) "Public trustee self-signup must be blocked (403)"

$gateLocked = Invoke-Api $router 'GET' '/api/student/paper?repoId=CORE-2026-MAIN&centerId=CTR-401' $stuTok $null
Assert-True ($gateLocked.Data.authorized -eq $false) "Student must be blocked while CTR-401 is locked"

# Organiser provisions 5 individual Key Holder accounts for CTR-401
$prov = Invoke-Api $router 'POST' '/api/admin/trustees/provision' $orgTok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-401'; resetPasswords = $true }
Assert-True ($prov.Status -eq 200 -and $prov.Data.credentials.Count -eq 5) "Provisioning 5 trustee logins failed"
$passcode = $prov.Data.centerPasscode

$detOrg = Invoke-Api $router 'GET' '/api/centers/detail?repoId=CORE-2026-MAIN&centerId=CTR-401' $orgTok $null
$offlineCap = $detOrg.Data.assignment.OfflinePayload
$capBytes = [System.Text.Encoding]::ASCII.GetByteCount($offlineCap)
Assert-True ($capBytes -le 200 -and $capBytes -gt 50) "Offline capsule byte length out of bounds: $capBytes"

# Log in as Key Holder #1, #3, and #5 using their Organiser-issued credentials
$kh1Login = Invoke-Api $router 'POST' '/api/auth/login' $null @{ username = $prov.Data.credentials[0].username; password = $prov.Data.credentials[0].password; demoQuick = $false }
$kh3Login = Invoke-Api $router 'POST' '/api/auth/login' $null @{ username = $prov.Data.credentials[2].username; password = $prov.Data.credentials[2].password; demoQuick = $false }
$kh5Login = Invoke-Api $router 'POST' '/api/auth/login' $null @{ username = $prov.Data.credentials[4].username; password = $prov.Data.credentials[4].password; demoQuick = $false }
Assert-True ($kh1Login.Status -eq 200 -and $kh3Login.Status -eq 200 -and $kh5Login.Status -eq 200) "Provisioned Key Holder logins failed"

$kh1Tok = $kh1Login.Data.Token
$kh3Tok = $kh3Login.Data.Token
$kh5Tok = $kh5Login.Data.Token

# Key Holder #1 must ONLY see Key Holder #1's shareToken and MUST NOT see #2..#5 or centerPasscode
$detKh1 = Invoke-Api $router 'GET' '/api/centers/detail?repoId=CORE-2026-MAIN&centerId=CTR-401' $kh1Tok $null
Assert-True ($null -ne $detKh1.Data.center.trustees[0].shareToken) "KH1 should see own shareToken"
Assert-True ($null -eq $detKh1.Data.center.trustees[1].shareToken) "KH1 must NOT see KH2 shareToken"
Assert-True ($null -eq $detKh1.Data.center.trustees[2].shareToken) "KH1 must NOT see KH3 shareToken"
Assert-True ($null -eq $detKh1.Data.center.centerPasscode) "Trustee detail must NOT expose centerPasscode"

# KH1 trying to submit KH2's token must return 403
$crossSubmit = Invoke-Api $router 'POST' '/api/trustee/submit' $kh1Tok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-401'; centerPasscode = $passcode; shareToken = $detOrg.Data.center.trustees[1].shareToken }
Assert-True ($crossSubmit.Status -eq 403) "KH1 submitting KH2 share must be rejected (403)"

$verOff = Invoke-Api $router 'POST' '/api/trustee/verify-offline' $kh1Tok @{
    repoId = 'CORE-2026-MAIN'; centerId = 'CTR-401'; centerPasscode = $passcode; offlinePayload = $offlineCap
}
Assert-True ($verOff.Data.ValidSignature -and $verOff.Data.ValidCredentials -and $verOff.Data.WithinWindow -and $verOff.Data.within200ByteLimit) "Offline capsule verification failed"

# Submit 2 distinct Key Holders' shares -> still partial
$s1 = Invoke-Api $router 'POST' '/api/trustee/submit' $kh1Tok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-401'; centerPasscode = $passcode; shareToken = $detKh1.Data.center.trustees[0].shareToken; offlineMode = $true; offlinePayload = $offlineCap }
$s2 = Invoke-Api $router 'POST' '/api/trustee/submit' $kh3Tok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-401'; centerPasscode = $passcode; shareToken = $prov.Data.credentials[2].shareToken; offlineMode = $true; offlinePayload = $offlineCap }
Assert-True ($s2.Data.unlocked -eq $false -and $s2.Data.sharesSubmitted -eq 2) "Should require 3 shares"

# Wrong passcode test
$badPin = Invoke-Api $router 'POST' '/api/trustee/submit' $kh5Tok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-401'; centerPasscode = 'WRONG-PIN'; shareToken = $prov.Data.credentials[4].shareToken }
Assert-True ($badPin.Status -eq 403) "Invalid passcode must return 403"

# 3rd valid Key Holder share unlocks offline center
$s3 = Invoke-Api $router 'POST' '/api/trustee/submit' $kh5Tok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-401'; centerPasscode = $passcode; shareToken = $prov.Data.credentials[4].shareToken; offlineMode = $true; offlinePayload = $offlineCap }
Assert-True ($s3.Data.unlocked -eq $true -and $s3.Data.lockStatus -eq 'RELEASED') "3rd trustee share should unlock CTR-401"

$paperResp = Invoke-Api $router 'GET' '/api/student/paper?repoId=CORE-2026-MAIN&centerId=CTR-401' $stuTok $null
Assert-True ($paperResp.Data.authorized -eq $true) "Student should access paper after 3/5 unlock"
Assert-True ($paperResp.Data.questions.Count -eq 90) "Student paper must have 90 questions"
Assert-True ($null -eq $paperResp.Data.questions[0].CorrectOptionIndex) "CorrectOptionIndex must not leak to student"

$ans = @{}
$ans[$paperResp.Data.questions[0].QuestionId] = 0
$ans[$paperResp.Data.questions[1].QuestionId] = 1
$subResp = Invoke-Api $router 'POST' '/api/student/submit' $stuTok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-401'; answers = $ans }
Assert-True ($subResp.Status -eq 200 -and $subResp.Data.ReceiptId.StartsWith('RCP-')) "Receipt generation failed"
Write-Host "   PASS: Offline capsule ($capBytes B <= 200B), 3/5 SSS unlock, student 90-Q delivery & receipt verified."

Write-Host "5) Testing Leak Intelligence & Attribution Engine (Exact, Partial, Modified+Fabricated, Collusion)..."
$samples = (Invoke-Api $router 'GET' '/api/forensics/samples?repoId=CORE-2026-MAIN' $orgTok $null).Data
$rExact = (Invoke-Api $router 'POST' '/api/forensics/analyze' $orgTok @{ repoId = 'CORE-2026-MAIN'; leakText = $samples[0].text }).Data
Assert-True ($rExact.SuspectCenters[0].CenterId -eq 'CTR-137') "Exact leak must rank CTR-137 #1, got $($rExact.SuspectCenters[0].CenterId)"
Assert-True ($rExact.ConfidenceLevel -eq 'HIGH') "Exact leak should have HIGH confidence, got $($rExact.ConfidenceLevel)"

$rPartial = (Invoke-Api $router 'POST' '/api/forensics/analyze' $orgTok @{ repoId = 'CORE-2026-MAIN'; leakText = $samples[1].text }).Data
Assert-True ($rPartial.UncertaintyNotes.Count -ge 1) "Partial leak must include explicit uncertainty notes"

$rModFab = (Invoke-Api $router 'POST' '/api/forensics/analyze' $orgTok @{ repoId = 'CORE-2026-MAIN'; leakText = $samples[2].text }).Data
Assert-True ($rModFab.FabricatedOrUnmatchedCount -eq 5) "Expected 5 fabricated items detected, got $($rModFab.FabricatedOrUnmatchedCount)"
Assert-True ($rModFab.ModifiedMatchCount -ge 10) "Expected >=10 modified matches, got $($rModFab.ModifiedMatchCount)"
Assert-True ($rModFab.SuspectCenters[0].CenterId -eq 'CTR-412') "Modified+Fab leak should identify CTR-412, got $($rModFab.SuspectCenters[0].CenterId)"

$rCol = (Invoke-Api $router 'POST' '/api/forensics/analyze' $orgTok @{ repoId = 'CORE-2026-MAIN'; leakText = $samples[3].text }).Data
Assert-True ($rCol.MultiCenterCollusionDetected -eq $true) "Collusion scenario must flag MultiCenterCollusionDetected"

$rFakeOnly = (Invoke-Api $router 'POST' '/api/forensics/analyze' $orgTok @{ repoId = 'CORE-2026-MAIN'; leakText = "1. Completely invented question about Mars telemetry protocol?\n2. Fictional quantum widget entropy?" }).Data
Assert-True ($rFakeOnly.ConfidenceLevel -eq 'INSUFFICIENT_OR_FABRICATED') "Pure fake leak must be INSUFFICIENT_OR_FABRICATED"
Write-Host "   PASS: All 5 Leak Forensics scenarios passed."

Write-Host "6) Testing Owner Database User Management & Exam Deletion..."
$dbSum = Invoke-Api $router 'GET' '/api/admin/db' $orgTok $null
Assert-True ($dbSum.Status -eq 200 -and $dbSum.Data.collections.users -ge 1) "DB summary failed"

$newUser = Invoke-Api $router 'POST' '/api/admin/users/create' $orgTok @{ role = 'student'; username = 'dbteststu'; password = 'secret99'; displayName = 'DB Test Student'; centerId = 'CTR-001' }
Assert-True ($newUser.Status -eq 201) "Admin user create failed"
$updUser = Invoke-Api $router 'POST' '/api/admin/users/update' $orgTok @{ userId = $newUser.Data.UserId; displayName = 'DB Test Updated'; centerId = 'CTR-002'; role = 'student' }
Assert-True ($updUser.Status -eq 200 -and $updUser.Data.CenterId -eq 'CTR-002') "Admin user update failed"
$delUser = Invoke-Api $router 'POST' '/api/admin/users/delete' $orgTok @{ userId = $newUser.Data.UserId }
Assert-True ($delUser.Status -eq 200) "Admin user delete failed"

$tmpExam = Invoke-Api $router 'POST' '/api/repos' $orgTok @{ repoId = 'TEMP-EXAM-DEL'; name = 'Temp Exam' }
Assert-True ($tmpExam.Status -eq 201) "Temp exam creation failed"
$delExam = Invoke-Api $router 'POST' '/api/repos/delete' $orgTok @{ repoId = 'TEMP-EXAM-DEL' }
Assert-True ($delExam.Status -eq 200) "Temp exam deletion failed"
$chainAfterDel = Invoke-Api $router 'GET' '/api/commits/verify' $orgTok $null
Assert-True ($chainAfterDel.Data.Valid -eq $true) "Hash chain must remain valid after exam deletion"
Write-Host "   PASS: Admin user CRUD, DB summary, exam deletion, and post-delete hash-chain verified."

Write-Host "7) Testing Add Center, Edit Center/PIN & Regenerate Keys, Delete Center..."
$addCtr = Invoke-Api $router 'POST' '/api/centers/add' $orgTok @{
    repoId = 'CORE-2026-MAIN'; centerId = 'CTR-501'; name = 'Added Test Center';
    city = 'Pune'; region = 'West Zone'; connectivityMode = 'OFFLINE';
    capacity = 200; centerPasscode = 'PIN-NEW501'
}
Assert-True ($addCtr.Status -eq 201 -and $addCtr.Data.CenterId -eq 'CTR-501') "Add center failed: $($addCtr.Raw)"

$updCtr = Invoke-Api $router 'POST' '/api/centers/update' $orgTok @{
    repoId = 'CORE-2026-MAIN'; centerId = 'CTR-501'; name = 'Edited Test Center';
    connectivityMode = 'OFFLINE'; centerPasscode = 'PIN-ROT999'; regenerateKeys = $true;
    trusteeNames = @('KH One','KH Two','KH Three','KH Four','KH Five')
}
Assert-True ($updCtr.Status -eq 200 -and $updCtr.Data.keysRegenerated -eq $true) "Update center & regenerate keys failed: $($updCtr.Raw)"

$det501 = Invoke-Api $router 'GET' '/api/centers/detail?repoId=CORE-2026-MAIN&centerId=CTR-501' $orgTok $null
Assert-True ($det501.Data.center.centerPasscode -eq 'PIN-ROT999') "Updated PIN mismatch"
Assert-True ($det501.Data.assignment.OfflinePayloadBytes -le 200) "Rotated offline payload > 200B"

$delCtr = Invoke-Api $router 'POST' '/api/centers/delete' $orgTok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-501' }
Assert-True ($delCtr.Status -eq 200 -and $delCtr.Data.totalCenters -eq 500) "Delete center failed"
Write-Host "   PASS: Add Center, Edit Center/PIN & Key Regeneration, Delete Center verified."

Write-Host "8) Testing Setter & Student Signup Block, Email Access Approval Queue & Mail Outbox..."
$blkStu = Invoke-Api $router 'POST' '/api/auth/register' $null @{ role = 'student'; username = 'roguestu'; password = 'password123'; displayName = 'Rogue Stu'; centerId = 'CTR-001' }
$blkSet = Invoke-Api $router 'POST' '/api/auth/register' $null @{ role = 'setter'; username = 'rogueset'; password = 'password123'; displayName = 'Rogue Set' }
Assert-True ($blkStu.Status -eq 403 -and $blkSet.Status -eq 403) "Student and Setter direct self-signup must return 403"

$liveExams = Invoke-Api $router 'GET' '/api/public/live-exams' $null $null
Assert-True ($liveExams.Status -eq 200 -and $liveExams.Data.Count -ge 1) "Public live-exams endpoint failed"
Assert-True ($liveExams.Data[0].centers.Count -ge 1 -and $null -ne $liveExams.Data[0].centers[0].centerId) "Live exams must include public center IDs"
Assert-True ($null -eq $liveExams.Data[0].centers[0].centerPasscode -and $null -eq $liveExams.Data[0].centers[0].trustees) "Public live-exams must not expose center PINs or trustee shares"

$badExamReq = Invoke-Api $router 'POST' '/api/auth/request-access' $null @{ role = 'student'; fullName = 'Bad'; email = 'badstu@example.com'; examId = 'NO-SUCH-EXAM'; centerId = 'CTR-001' }
Assert-True ($badExamReq.Status -eq 400) "Unknown Exam ID must return 400"

$badEmailReq = Invoke-Api $router 'POST' '/api/auth/request-access' $null @{ role = 'student'; fullName = 'Bad Email'; email = 'not-an-email'; examId = 'CORE-2026-MAIN'; centerId = 'CTR-001' }
Assert-True ($badEmailReq.Status -eq 400) "Invalid email must return 400"

$reqStu = Invoke-Api $router 'POST' '/api/auth/request-access' $null @{ role = 'student'; fullName = 'Pending Candidate'; email = 'pendstu01@example.com'; examId = 'CORE-2026-MAIN'; centerId = 'CTR-001' }
$reqSet = Invoke-Api $router 'POST' '/api/auth/request-access' $null @{ role = 'setter'; fullName = 'Pending Setter'; email = 'pendset01@example.com'; examId = 'CORE-2026-MAIN' }
Assert-True ($reqStu.Status -eq 202 -and $reqSet.Status -eq 202) "Access requests should return 202"

# Cannot log in before organiser approval
$preStuLogin = Invoke-Api $router 'POST' '/api/auth/login' $null @{ username = 'pendstu01@example.com'; password = 'any'; demoQuick = $false }
Assert-True ($preStuLogin.Status -eq 401) "Unapproved requester must not log in"

$appStu = Invoke-Api $router 'POST' '/api/admin/requests/decide' $orgTok @{ requestId = $reqStu.Data.requestId; decision = 'APPROVE'; centerId = 'CTR-001' }
$appSet = Invoke-Api $router 'POST' '/api/admin/requests/decide' $orgTok @{ requestId = $reqSet.Data.requestId; decision = 'APPROVE'; setterId = 'SET-03' }
Assert-True ($appStu.Status -eq 200 -and $appSet.Status -eq 200) "Organiser approval failed"

$emailsOutbox = Invoke-Api $router 'GET' '/api/admin/emails' $orgTok $null
Assert-True ($emailsOutbox.Status -eq 200 -and $emailsOutbox.Data.total -ge 2) "Sent emails outbox must contain dispatched credential mails"
$hasStuMail = $emailsOutbox.Data.items | Where-Object { $_.ToEmail -eq 'pendstu01@example.com' -and $_.Body.Contains($appStu.Data.IssuedPassword) }
$hasSetMail = $emailsOutbox.Data.items | Where-Object { $_.ToEmail -eq 'pendset01@example.com' -and $_.Body.Contains($appSet.Data.IssuedPassword) }
Assert-True ($null -ne $hasStuMail -and $null -ne $hasSetMail) "Credential email body missing email or issued password"

$postStuLogin = Invoke-Api $router 'POST' '/api/auth/login' $null @{ username = 'pendstu01@example.com'; password = $appStu.Data.IssuedPassword; demoQuick = $false }
$postSetLogin = Invoke-Api $router 'POST' '/api/auth/login' $null @{ username = 'pendset01@example.com'; password = $appSet.Data.IssuedPassword; demoQuick = $false }
Assert-True ($postStuLogin.Status -eq 200 -and $postSetLogin.Status -eq 200) "Approved Student and Setter must log in with Email and emailed password"

$provSetters = Invoke-Api $router 'POST' '/api/admin/setters/provision' $orgTok @{ repoId = 'CORE-2026-MAIN'; resetPasswords = $false }
Assert-True ($provSetters.Status -eq 200 -and $provSetters.Data.count -eq 40) "Setter bulk provision failed"
$provStudents = Invoke-Api $router 'POST' '/api/admin/students/provision' $orgTok @{ repoId = 'CORE-2026-MAIN'; centerId = 'CTR-001'; count = 2 }
Assert-True ($provStudents.Status -eq 200 -and $provStudents.Data.createdCount -eq 2) "Student provision failed"
Write-Host "   PASS: Blocked direct signup, Email access approval, Mail Outbox, and Setter/Student provisioning verified."

# Clean up scratch data
Remove-Item -Recurse -Force $TestDataDir
Write-Host "`nALL GHOST PAPERS AUTOMATED VERIFICATION TESTS PASSED!" -ForegroundColor Green

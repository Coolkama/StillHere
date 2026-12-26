# SH-001 — Google Apps Script email delivery

Date: 26 December 2026
Status: Passed (manual experiment)

## Objective
Verify that a user-owned Google Apps Script project can execute cloud-hosted code and send email without paid infrastructure.

## Procedure
Create a standalone project named StillHere-Test, save the function below, run it, review the OAuth permissions, and check the recipient inbox. Run it again to check whether consent is repeated.

```javascript
function helloStillHere() {
    const email = Session.getEffectiveUser().getEmail();
    MailApp.sendEmail({
        to: email,
        subject: 'StillHere - Test 001',
        body: 'Your personal cloud backend is working.\nSent at: ' + new Date().toISOString()
    });
    console.log('Email sent to: ' + email);
}
```

The example above reproduces the functional test with personal greeting removed.

## Results
- First run displayed an unverified application warning and required explicit consent to send email as the user.
- User confirmed receipt of the test email.
- User reported that a second execution of the same test did not require consent again.
- No paid infrastructure was required for this experiment.

## Limitations
Repeat execution was user-reported. Unattended triggers, public distribution, automatic provisioning, OAuth verification, permission longevity and delivery reliability remain untested. No personal email address or recording is stored in this repository.

## Conclusion
Manual execution and email delivery are feasible. This does not yet establish unattended operation.

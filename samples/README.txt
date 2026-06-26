SAMPLE PDF FILES
================

Place the following files in this folder before running the pipeline:

  FL-180.pdf   — A filled (or blank) FL-180 Judgment (Family Law) form.
                 Source: San Diego Superior Court or courts.ca.gov
                 The pipeline will read its AcroForm fields directly.

  D-290.pdf    — The blank D-290 Judgment Information Sheet template.
                 Source: San Diego Superior Court (SDSC D-290, New 4/18).
                 The pipeline will fill this form's AcroForm fields.

Step 0 (Inspector):
  Run CourtJudgment.Cli with --inspect to enumerate every AcroField
  in both PDFs and dump them to console + JSON. Do this FIRST to learn
  the exact widget names used in each form before configuring the schema.

Note:
  These files are excluded from source control (.gitignore) because they
  may contain Personally Identifiable Information (PII).

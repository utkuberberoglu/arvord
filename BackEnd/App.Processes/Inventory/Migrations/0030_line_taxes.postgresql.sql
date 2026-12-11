/* Inventory on PostgreSQL: a line's tax is one of the company's own taxes (owner's decision 2026-11-25), as
   0030_line_taxes.sqlserver.sql does on SQL Server (recorded as 0030_line_taxes.sql). The company defines its taxes itself
   (process.TaxRate: a name it types and a rate) and a purchase's or a sale's line points to one ("TaxRateId", NULL = no tax)
   instead of keeping a percentage of its own: the rate is kept on the tax only. The core has just added
   "PurchaseLine"."TaxRateId" and "SaleLine"."TaxRateId" (uuid NULL); it makes their keys "FK_PurchaseLine_TaxRateId" and
   "FK_SaleLine_TaxRateId" (-> "TaxRate") and their indexes just after this file. Here:
   1. a tax's rate takes up to four decimals: "TaxRate"."Percentage" numeric(5,2) -> numeric(7,4) NOT NULL, still 0-100
      ("CK_TaxRate_Percent" stays);
   2. each line's "TaxPercent" becomes its link: the tax in use with exactly that rate when there is exactly one; otherwise a
      tax named "Tax N%" made for that rate, already taken out of use ("IsDeleted" TRUE: in nobody's list; the line keeps
      it); a line without a percentage, or with 0 when no tax in use has 0, has no tax;
   3. "TaxPercent" goes from both tables; "CK_PurchaseLine_Terms" and "CK_SaleLine_Terms" are made again without it.
   A database made after this never had "TaxPercent" (0001 makes the end state): then 1 changes nothing and 3 makes the two
   rules again as they are. Runs once.
   Customer data impact: every purchase and sale line that had a tax percentage keeps its tax amount - it now points to a
   tax of that same rate (the company's one in use with that rate when there is exactly one; else a new tax "Tax N%", taken
   out of use, which only those lines keep); "TaxPercent" goes. Totals and reports are unchanged. A line with no
   percentage, or 0% where the company has no 0% tax, has no tax. */

-- 1. a rate with up to four decimals
ALTER TABLE "process"."TaxRate" ALTER COLUMN "Percentage" TYPE numeric(7,4);

-- 2. a line's percentage becomes its tax (inventory_line_taxes: each rate the lines have, and the tax it becomes)
DO $$
DECLARE
    on_purchases boolean := EXISTS (SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'process' AND table_name = 'PurchaseLine' AND column_name = 'TaxPercent');
    on_sales boolean := EXISTS (SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'process' AND table_name = 'SaleLine' AND column_name = 'TaxPercent');
BEGIN
    IF NOT (on_purchases OR on_sales) THEN
        RETURN;
    END IF;
    CREATE TEMP TABLE inventory_line_taxes ("Percentage" numeric(5,2) PRIMARY KEY, "TaxRateId" uuid NULL) ON COMMIT DROP;
    IF on_purchases THEN
        EXECUTE 'INSERT INTO inventory_line_taxes ("Percentage")
                 SELECT DISTINCT "TaxPercent" FROM "process"."PurchaseLine" WHERE "TaxPercent" IS NOT NULL
                 ON CONFLICT DO NOTHING';
    END IF;
    IF on_sales THEN
        EXECUTE 'INSERT INTO inventory_line_taxes ("Percentage")
                 SELECT DISTINCT "TaxPercent" FROM "process"."SaleLine" WHERE "TaxPercent" IS NOT NULL
                 ON CONFLICT DO NOTHING';
    END IF;

    -- the one tax in use with exactly that rate
    UPDATE inventory_line_taxes r SET "TaxRateId" = t."Id"
    FROM "process"."TaxRate" t
    WHERE t."IsDeleted" = FALSE AND t."Percentage" = r."Percentage"
      AND (SELECT COUNT(*) FROM "process"."TaxRate" o WHERE o."IsDeleted" = FALSE AND o."Percentage" = r."Percentage") = 1;

    -- else a tax made for it, out of use - but 0 with no tax in use at 0 is no tax
    UPDATE inventory_line_taxes SET "TaxRateId" = gen_random_uuid()
    WHERE "TaxRateId" IS NULL
      AND ("Percentage" <> 0 OR EXISTS (SELECT 1 FROM "process"."TaxRate" t WHERE t."IsDeleted" = FALSE AND t."Percentage" = 0));
    INSERT INTO "process"."TaxRate" ("Id", "Name", "Percentage", "IsDeleted", "CreatedAt")
    SELECT r."TaxRateId", 'Tax ' || trim_scale(r."Percentage")::text || '%', r."Percentage", TRUE, (now() AT TIME ZONE 'utc')
    FROM inventory_line_taxes r
    WHERE r."TaxRateId" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "process"."TaxRate" t WHERE t."Id" = r."TaxRateId");

    IF on_purchases THEN
        EXECUTE 'UPDATE "process"."PurchaseLine" l SET "TaxRateId" = r."TaxRateId"
                 FROM inventory_line_taxes r
                 WHERE r."Percentage" = l."TaxPercent" AND l."TaxRateId" IS NULL AND r."TaxRateId" IS NOT NULL';
    END IF;
    IF on_sales THEN
        EXECUTE 'UPDATE "process"."SaleLine" l SET "TaxRateId" = r."TaxRateId"
                 FROM inventory_line_taxes r
                 WHERE r."Percentage" = l."TaxPercent" AND l."TaxRateId" IS NULL AND r."TaxRateId" IS NOT NULL';
    END IF;
END $$;

-- 3. "TaxPercent" goes; the lines' rules are made again without it
ALTER TABLE "process"."PurchaseLine" DROP CONSTRAINT IF EXISTS "CK_PurchaseLine_Terms";
ALTER TABLE "process"."SaleLine" DROP CONSTRAINT IF EXISTS "CK_SaleLine_Terms";
ALTER TABLE "process"."PurchaseLine" DROP COLUMN IF EXISTS "TaxPercent";
ALTER TABLE "process"."SaleLine" DROP COLUMN IF EXISTS "TaxPercent";
ALTER TABLE "process"."PurchaseLine" ADD CONSTRAINT "CK_PurchaseLine_Terms" CHECK ("DiscountPercent" IS NULL OR "DiscountPercent" >= 0 AND "DiscountPercent" <= 100);
ALTER TABLE "process"."SaleLine" ADD CONSTRAINT "CK_SaleLine_Terms" CHECK (("DiscountPercent" IS NULL OR "DiscountPercent" >= 0 AND "DiscountPercent" <= 100) AND ("UnitCost" IS NULL OR "UnitCost" >= 0));

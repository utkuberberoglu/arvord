/* Inventory on PostgreSQL: the rules the database keeps itself, and the rows a new database starts with. The core
   made the tables and columns from Models/ just before this file; it adds the [References] keys and the [Index] /
   [Unique] indexes just after. Runs once (process.DataMigrations, recorded as 0001_rules.sql).
   The SQL Server files 0001 to 0029 grew the module step by step and moved the rows of older shapes along; a
   PostgreSQL database never had those shapes (PostgreSQL came on 2026-11-02), so this one file makes their end
   state on a new database: the same checks, keys, indexes and rows, by the same names.
   - checks: no negative stock, quantities above zero, the lists of values, percentages within 0-100
   - codes and names unique among the rows not deleted (filtered: a removed one frees its name), one default
     warehouse, currency, recipe per item, address per company and kind, main contact per company
   - a purchase, a sale, a production, a repair and a transfer share the Id of the process they belong to
   - composite keys: a lot belongs to its item, a barcode's unit is one of its item's units, an opportunity and a
     contact belong to the document's company
   - the rows: the main warehouse and its type, units, currencies (USD the default), countries (ISO 3166), activity
     types, lead sources, opportunity stages and lost reasons */

-- The keys the composite foreign keys below point to (the models' [Unique]; made here first).
CREATE UNIQUE INDEX "UQ_ItemLot_Id_ItemId" ON "process"."ItemLot" ("Id", "ItemId");
CREATE UNIQUE INDEX "UQ_ItemUnitConversion_ItemId_UnitOfMeasureId" ON "process"."ItemUnitConversion" ("ItemId", "UnitOfMeasureId");
CREATE UNIQUE INDEX "UQ_Opportunity_Id_CompanyId" ON "process"."Opportunity" ("Id", "CompanyId");
CREATE UNIQUE INDEX "UQ_CompanyContact_CompanyId_ContactId" ON "process"."CompanyContact" ("CompanyId", "ContactId");

-- Checks
ALTER TABLE "process"."Currency" ADD CONSTRAINT "CK_Currency_Decimals" CHECK ("Decimals" >= 0 AND "Decimals" <= 4);
ALTER TABLE "process"."Company" ADD CONSTRAINT "CK_Company_Kind" CHECK ("IsCustomer" = TRUE OR "IsSupplier" = TRUE OR "IsOwnCompany" = TRUE);
ALTER TABLE "process"."Company" ADD CONSTRAINT "CK_Company_PaymentDays" CHECK ("PaymentDays" IS NULL OR "PaymentDays" >= 0);
ALTER TABLE "process"."Company" ADD CONSTRAINT "CK_Company_Parent" CHECK ("ParentCompanyId" IS NULL OR "ParentCompanyId" <> "Id");
ALTER TABLE "process"."CompanyAddress" ADD CONSTRAINT "CK_CompanyAddress_Kind" CHECK ("Kind" IN ('Billing', 'Shipping', 'Other'));
ALTER TABLE "process"."Purchase" ADD CONSTRAINT "CK_Purchase_PaymentDays" CHECK ("PaymentDays" IS NULL OR "PaymentDays" >= 0);
ALTER TABLE "process"."Sale" ADD CONSTRAINT "CK_Sale_PaymentDays" CHECK ("PaymentDays" IS NULL OR "PaymentDays" >= 0);
-- (a line's tax is a link since 2026-11-25, 0030: a database that ran this file before then gets the same rules there)
ALTER TABLE "process"."PurchaseLine" ADD CONSTRAINT "CK_PurchaseLine_Terms" CHECK ("DiscountPercent" IS NULL OR "DiscountPercent" >= 0 AND "DiscountPercent" <= 100);
ALTER TABLE "process"."SaleLine" ADD CONSTRAINT "CK_SaleLine_Terms" CHECK (("DiscountPercent" IS NULL OR "DiscountPercent" >= 0 AND "DiscountPercent" <= 100) AND ("UnitCost" IS NULL OR "UnitCost" >= 0));
ALTER TABLE "process"."OpportunityStage" ADD CONSTRAINT "CK_OpportunityStage_Kind" CHECK ("Kind" IN ('Open', 'Won', 'Lost'));
ALTER TABLE "process"."OpportunityStage" ADD CONSTRAINT "CK_OpportunityStage_Probability" CHECK ("DefaultProbability" IS NULL OR "DefaultProbability" >= 0 AND "DefaultProbability" <= 100);
ALTER TABLE "process"."Opportunity" ADD CONSTRAINT "CK_Opportunity_Amount" CHECK ("EstimatedAmount" IS NULL OR "EstimatedAmount" >= 0 AND "CurrencyId" IS NOT NULL);
ALTER TABLE "process"."Opportunity" ADD CONSTRAINT "CK_Opportunity_Probability" CHECK ("Probability" IS NULL OR "Probability" >= 0 AND "Probability" <= 100);
ALTER TABLE "process"."Lead" ADD CONSTRAINT "CK_Lead_Name" CHECK ("LastName" IS NOT NULL OR "CompanyName" IS NOT NULL);
ALTER TABLE "process"."Lead" ADD CONSTRAINT "CK_Lead_Disqualified" CHECK ("DisqualifiedAt" IS NULL OR "ConvertedCompanyId" IS NULL AND "ConvertedContactId" IS NULL AND "ConvertedOpportunityId" IS NULL);
ALTER TABLE "process"."Lead" ADD CONSTRAINT "CK_Lead_Converted" CHECK ("ConvertedContactId" IS NULL AND "ConvertedOpportunityId" IS NULL OR "ConvertedCompanyId" IS NOT NULL);
ALTER TABLE "process"."CompanyActivity" ADD CONSTRAINT "CK_CompanyActivity_With" CHECK ("CompanyId" IS NOT NULL OR "LeadId" IS NOT NULL);
ALTER TABLE "process"."CompanyActivity" ADD CONSTRAINT "CK_CompanyActivity_Company" CHECK ("ContactId" IS NULL AND "OpportunityId" IS NULL OR "CompanyId" IS NOT NULL);
ALTER TABLE "process"."Stock" ADD CONSTRAINT "CK_Stock_NotNegative" CHECK ("Ready" >= 0);
ALTER TABLE "process"."ItemRecipeLine" ADD CONSTRAINT "CK_ItemRecipeLine_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."ProductionItemPart" ADD CONSTRAINT "CK_ProductionItemPart_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."ProductionItemPart" ADD CONSTRAINT "CK_ProductionItemPart_NotItself" CHECK ("ReplacesItemId" IS NULL OR "ReplacesItemId" <> "ItemId");
ALTER TABLE "process"."PurchaseLine" ADD CONSTRAINT "CK_PurchaseLine_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."PurchaseLine" ADD CONSTRAINT "CK_PurchaseLine_Price" CHECK ("UnitPrice" >= 0);
ALTER TABLE "process"."SaleLine" ADD CONSTRAINT "CK_SaleLine_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."SaleLine" ADD CONSTRAINT "CK_SaleLine_Price" CHECK ("UnitPrice" >= 0);
ALTER TABLE "process"."ProductionItem" ADD CONSTRAINT "CK_ProductionItem_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."ProductionRelation" ADD CONSTRAINT "CK_ProductionRelation_NotItself" CHECK ("ParentProductionId" <> "ChildProductionId");
ALTER TABLE "process"."SupplierPrice" ADD CONSTRAINT "CK_SupplierPrice_Price" CHECK ("UnitPrice" >= 0);
ALTER TABLE "process"."SupplierPrice" ADD CONSTRAINT "CK_SupplierPrice_Quantity" CHECK ("Quantity" IS NULL OR "Quantity" > 0);
ALTER TABLE "process"."ItemAlternate" ADD CONSTRAINT "CK_ItemAlternate_NotItself" CHECK ("ItemId" <> "AlternateItemId");
ALTER TABLE "process"."UnitOfMeasure" ADD CONSTRAINT "CK_UnitOfMeasure_Decimals" CHECK ("Decimals" >= 0 AND "Decimals" <= 6);
ALTER TABLE "process"."ItemRecipeLine" ADD CONSTRAINT "CK_ItemRecipeLine_ScrapPercent" CHECK ("ScrapPercent" IS NULL OR "ScrapPercent" >= 0 AND "ScrapPercent" < 100);
ALTER TABLE "process"."ItemRecipe" ADD CONSTRAINT "CK_ItemRecipe_LossPercent" CHECK ("LossPercent" IS NULL OR "LossPercent" >= 0 AND "LossPercent" < 100);
ALTER TABLE "process"."ItemRecipe" ADD CONSTRAINT "CK_ItemRecipe_StandardSeconds" CHECK ("StandardSeconds" IS NULL OR "StandardSeconds" > 0);
ALTER TABLE "process"."Item" ADD CONSTRAINT "CK_Item_Tracking" CHECK ("Tracking" IN ('None', 'Lot', 'Serial'));
ALTER TABLE "process"."Item" ADD CONSTRAINT "CK_Item_ShelfLifeDays" CHECK ("ShelfLifeDays" IS NULL OR "ShelfLifeDays" > 0);
ALTER TABLE "process"."ItemLot" ADD CONSTRAINT "CK_ItemLot_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."ItemLotDelivery" ADD CONSTRAINT "CK_ItemLotDelivery_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."RepairFault" ADD CONSTRAINT "CK_RepairFault_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."RepairPart" ADD CONSTRAINT "CK_RepairPart_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."Item" ADD CONSTRAINT "CK_Item_WarrantyMonths" CHECK ("WarrantyMonths" IS NULL OR "WarrantyMonths" > 0);
ALTER TABLE "process"."ProductionLog" ADD CONSTRAINT "CK_ProductionLog_Ended" CHECK ("EndedAt" IS NULL OR "EndedAt" > "StartedAt");
ALTER TABLE "process"."ProductionLog" ADD CONSTRAINT "CK_ProductionLog_Quantity" CHECK ("Quantity" >= 0 AND "ScrapQuantity" >= 0);
ALTER TABLE "process"."ProductionLog" ADD CONSTRAINT "CK_ProductionLog_StandardSeconds" CHECK ("StandardSeconds" IS NULL OR "StandardSeconds" > 0);
ALTER TABLE "process"."ItemFile" ADD CONSTRAINT "CK_ItemFile_Kind" CHECK ("Kind" IN ('Image', 'Document'));
ALTER TABLE "process"."ItemUnitConversion" ADD CONSTRAINT "CK_ItemUnitConversion_Factor" CHECK ("Factor" > 0);
ALTER TABLE "process"."TaxRate" ADD CONSTRAINT "CK_TaxRate_Percent" CHECK ("Percentage" >= 0 AND "Percentage" <= 100);
ALTER TABLE "process"."ItemPrice" ADD CONSTRAINT "CK_ItemPrice_UnitPrice" CHECK ("UnitPrice" >= 0);
ALTER TABLE "process"."ItemReorderLevel" ADD CONSTRAINT "CK_ItemReorderLevel_Quantity" CHECK ("ReorderLevel" >= 0 AND ("ReorderQuantity" IS NULL OR "ReorderQuantity" > 0));
ALTER TABLE "process"."SupplierItem" ADD CONSTRAINT "CK_SupplierItem_Terms" CHECK (("LeadTimeDays" IS NULL OR "LeadTimeDays" > 0) AND ("MinOrderQuantity" IS NULL OR "MinOrderQuantity" > 0));
ALTER TABLE "process"."Item" ADD CONSTRAINT "CK_Item_Size" CHECK (("WeightKg" IS NULL OR "WeightKg" > 0) AND ("LengthMm" IS NULL OR "LengthMm" > 0) AND ("WidthMm" IS NULL OR "WidthMm" > 0) AND ("HeightMm" IS NULL OR "HeightMm" > 0));
ALTER TABLE "process"."StockTransfer" ADD CONSTRAINT "CK_StockTransfer_Warehouses" CHECK ("FromWarehouseId" <> "ToWarehouseId");
ALTER TABLE "process"."StockTransferLine" ADD CONSTRAINT "CK_StockTransferLine_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."PurchaseReceipt" ADD CONSTRAINT "CK_PurchaseReceipt_Quantity" CHECK ("Quantity" > 0);
ALTER TABLE "process"."SaleDelivery" ADD CONSTRAINT "CK_SaleDelivery_Quantity" CHECK ("Quantity" > 0);

-- Foreign keys the models do not make: composite ones (the row belongs to the same item / company) and the
-- process a document shares its Id with.
ALTER TABLE "process"."ProductionItemPart" ADD CONSTRAINT "FK_ProductionItemPart_ItemLotOfItem" FOREIGN KEY ("ItemLotId", "ItemId") REFERENCES "process"."ItemLot" ("Id", "ItemId");
ALTER TABLE "process"."Repair" ADD CONSTRAINT "FK_Repair_ItemLotOfItem" FOREIGN KEY ("ItemLotId", "ItemId") REFERENCES "process"."ItemLot" ("Id", "ItemId");
ALTER TABLE "process"."RepairFault" ADD CONSTRAINT "FK_RepairFault_ItemLotOfItem" FOREIGN KEY ("ItemLotId", "ItemId") REFERENCES "process"."ItemLot" ("Id", "ItemId");
ALTER TABLE "process"."RepairPart" ADD CONSTRAINT "FK_RepairPart_ItemLotOfItem" FOREIGN KEY ("ItemLotId", "ItemId") REFERENCES "process"."ItemLot" ("Id", "ItemId");
ALTER TABLE "process"."StockTransferLine" ADD CONSTRAINT "FK_StockTransferLine_ItemLotOfItem" FOREIGN KEY ("ItemLotId", "ItemId") REFERENCES "process"."ItemLot" ("Id", "ItemId");
ALTER TABLE "process"."ItemBarcode" ADD CONSTRAINT "FK_ItemBarcode_UnitOfItem" FOREIGN KEY ("ItemId", "UnitOfMeasureId") REFERENCES "process"."ItemUnitConversion" ("ItemId", "UnitOfMeasureId");
ALTER TABLE "process"."Lead" ADD CONSTRAINT "FK_Lead_OpportunityOfCompany" FOREIGN KEY ("ConvertedOpportunityId", "ConvertedCompanyId") REFERENCES "process"."Opportunity" ("Id", "CompanyId");
ALTER TABLE "process"."Sale" ADD CONSTRAINT "FK_Sale_OpportunityOfCompany" FOREIGN KEY ("OpportunityId", "CompanyId") REFERENCES "process"."Opportunity" ("Id", "CompanyId");
ALTER TABLE "process"."CompanyActivity" ADD CONSTRAINT "FK_CompanyActivity_OpportunityOfCompany" FOREIGN KEY ("OpportunityId", "CompanyId") REFERENCES "process"."Opportunity" ("Id", "CompanyId");
ALTER TABLE "process"."Purchase" ADD CONSTRAINT "FK_Purchase_Request" FOREIGN KEY ("Id") REFERENCES "WorkflowInstances" ("Id");
ALTER TABLE "process"."Sale" ADD CONSTRAINT "FK_Sale_Request" FOREIGN KEY ("Id") REFERENCES "WorkflowInstances" ("Id");
ALTER TABLE "process"."Production" ADD CONSTRAINT "FK_Production_Request" FOREIGN KEY ("Id") REFERENCES "WorkflowInstances" ("Id");
ALTER TABLE "process"."Repair" ADD CONSTRAINT "FK_Repair_Request" FOREIGN KEY ("Id") REFERENCES "WorkflowInstances" ("Id");
ALTER TABLE "process"."StockTransfer" ADD CONSTRAINT "FK_StockTransfer_Request" FOREIGN KEY ("Id") REFERENCES "WorkflowInstances" ("Id");
ALTER TABLE "process"."Purchase" ADD CONSTRAINT "FK_Purchase_ContactOfCompany" FOREIGN KEY ("CompanyId", "ContactId") REFERENCES "process"."CompanyContact" ("CompanyId", "ContactId");
ALTER TABLE "process"."Sale" ADD CONSTRAINT "FK_Sale_ContactOfCompany" FOREIGN KEY ("CompanyId", "ContactId") REFERENCES "process"."CompanyContact" ("CompanyId", "ContactId");
ALTER TABLE "process"."Opportunity" ADD CONSTRAINT "FK_Opportunity_ContactOfCompany" FOREIGN KEY ("CompanyId", "ContactId") REFERENCES "process"."CompanyContact" ("CompanyId", "ContactId");
ALTER TABLE "process"."Lead" ADD CONSTRAINT "FK_Lead_ContactOfCompany" FOREIGN KEY ("ConvertedCompanyId", "ConvertedContactId") REFERENCES "process"."CompanyContact" ("CompanyId", "ContactId");
ALTER TABLE "process"."CompanyActivity" ADD CONSTRAINT "FK_CompanyActivity_ContactOfCompany" FOREIGN KEY ("CompanyId", "ContactId") REFERENCES "process"."CompanyContact" ("CompanyId", "ContactId");

-- Unique keys the models do not make (filtered: among the rows not deleted, one default ...)
CREATE UNIQUE INDEX "UQ_ItemRecipe_ActiveName" ON "process"."ItemRecipe" ("ItemId", "Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_ItemRecipe_Default" ON "process"."ItemRecipe" ("ItemId") WHERE "IsDefault" = TRUE AND "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_LeadSource_ActiveName" ON "process"."LeadSource" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_OpportunityLostReason_ActiveName" ON "process"."OpportunityLostReason" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_OpportunityStage_ActiveName" ON "process"."OpportunityStage" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_PriceList_ActiveName" ON "process"."PriceList" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_ProductionItemPart_NoLot" ON "process"."ProductionItemPart" ("ProductionItemId", "ItemId") WHERE "ItemLotId" IS NULL;
CREATE UNIQUE INDEX "UQ_RepairPart_NoLot" ON "process"."RepairPart" ("RepairId", "ItemId") WHERE "ItemLotId" IS NULL;
CREATE UNIQUE INDEX "UQ_RepairReason_ActiveName" ON "process"."RepairReason" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_StockTransferLine_NoLot" ON "process"."StockTransferLine" ("StockTransferId", "ItemId") WHERE "ItemLotId" IS NULL;
CREATE UNIQUE INDEX "UQ_TaxRate_ActiveName" ON "process"."TaxRate" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_UnitOfMeasure_ActiveCode" ON "process"."UnitOfMeasure" ("Code") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_Warehouse_ActiveName" ON "process"."Warehouse" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_Warehouse_Default" ON "process"."Warehouse" ("IsDefault") WHERE "IsDefault" = TRUE AND "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_WarehouseType_ActiveName" ON "process"."WarehouseType" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_ActivityType_ActiveName" ON "process"."ActivityType" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_Brand_ActiveName" ON "process"."Brand" ("Name") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_Company_ActiveCode" ON "process"."Company" ("Code") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_Company_OwnCompany" ON "process"."Company" ("IsOwnCompany") WHERE "IsOwnCompany" = TRUE AND "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_CompanyAddress_Default" ON "process"."CompanyAddress" ("CompanyId", "Kind") WHERE "IsDefault" = TRUE;
CREATE UNIQUE INDEX "UQ_CompanyContact_Primary" ON "process"."CompanyContact" ("CompanyId") WHERE "IsPrimary" = TRUE AND "LeftAt" IS NULL;
CREATE UNIQUE INDEX "UQ_Currency_Default" ON "process"."Currency" ("IsDefault") WHERE "IsDefault" = TRUE AND "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_Item_ActiveCode" ON "process"."Item" ("Code") WHERE "IsDeleted" = FALSE;
CREATE UNIQUE INDEX "UQ_Item_ActiveBrandModel" ON "process"."Item" ("BrandId", "Model") WHERE "IsDeleted" = FALSE AND "BrandId" IS NOT NULL AND "Model" IS NOT NULL;

-- Rows a new database starts with (ids made here; nothing points to them by a fixed id)
INSERT INTO "process"."WarehouseType" ("Id", "Name", "IsDeleted", "CreatedAt")
VALUES (gen_random_uuid(), 'Main', FALSE, (now() AT TIME ZONE 'utc'));
INSERT INTO "process"."Warehouse" ("Id", "Name", "WarehouseTypeId", "IsDefault", "IsDeleted", "CreatedAt")
SELECT gen_random_uuid(), 'Main', t."Id", TRUE, FALSE, (now() AT TIME ZONE 'utc') FROM "process"."WarehouseType" t WHERE t."Name" = 'Main';
INSERT INTO "process"."UnitOfMeasure" ("Id", "Code", "Name", "Decimals", "IsDeleted", "CreatedAt")
SELECT gen_random_uuid(), u."Code", u."Name", u."Decimals", FALSE, (now() AT TIME ZONE 'utc') FROM (VALUES
    ('pcs', 'Piece', 0), ('kg', 'Kilogram', 3), ('g', 'Gram', 3), ('m', 'Metre', 3),
    ('cm', 'Centimetre', 3), ('mm', 'Millimetre', 3), ('l', 'Litre', 3), ('ml', 'Millilitre', 3)
) u ("Code", "Name", "Decimals");
INSERT INTO "process"."Currency" ("Id", "Code", "Name", "Symbol", "Decimals", "IsDefault", "IsDeleted", "CreatedAt")
SELECT gen_random_uuid(), c."Code", c."Name", chr(c."Symbol"), c."Decimals", c."IsDefault", FALSE, (now() AT TIME ZONE 'utc') FROM (VALUES
    ('USD', 'US Dollar', 36, 2, TRUE), ('EUR', 'Euro', 8364, 2, FALSE),
    ('TRY', 'Turkish Lira', 8378, 2, FALSE), ('CNY', 'Chinese Yuan', 165, 2, FALSE)
) c ("Code", "Name", "Symbol", "Decimals", "IsDefault");
INSERT INTO "process"."Country" ("Id", "Code", "Name")
SELECT gen_random_uuid(), c."Code", c."Name" FROM (VALUES
    ('AD', 'Andorra'), ('AE', 'United Arab Emirates'), ('AF', 'Afghanistan'), ('AG', 'Antigua and Barbuda'),
    ('AI', 'Anguilla'), ('AL', 'Albania'), ('AM', 'Armenia'), ('AO', 'Angola'),
    ('AQ', 'Antarctica'), ('AR', 'Argentina'), ('AS', 'American Samoa'), ('AT', 'Austria'),
    ('AU', 'Australia'), ('AW', 'Aruba'), ('AX', 'Aland Islands'), ('AZ', 'Azerbaijan'),
    ('BA', 'Bosnia and Herzegovina'), ('BB', 'Barbados'), ('BD', 'Bangladesh'), ('BE', 'Belgium'),
    ('BF', 'Burkina Faso'), ('BG', 'Bulgaria'), ('BH', 'Bahrain'), ('BI', 'Burundi'),
    ('BJ', 'Benin'), ('BL', 'Saint Barthelemy'), ('BM', 'Bermuda'), ('BN', 'Brunei Darussalam'),
    ('BO', 'Bolivia'), ('BQ', 'Bonaire, Sint Eustatius and Saba'), ('BR', 'Brazil'), ('BS', 'Bahamas'),
    ('BT', 'Bhutan'), ('BV', 'Bouvet Island'), ('BW', 'Botswana'), ('BY', 'Belarus'),
    ('BZ', 'Belize'), ('CA', 'Canada'), ('CC', 'Cocos (Keeling) Islands'), ('CD', 'Congo, Democratic Republic of the'),
    ('CF', 'Central African Republic'), ('CG', 'Congo'), ('CH', 'Switzerland'), ('CI', 'Cote d''Ivoire'),
    ('CK', 'Cook Islands'), ('CL', 'Chile'), ('CM', 'Cameroon'), ('CN', 'China'),
    ('CO', 'Colombia'), ('CR', 'Costa Rica'), ('CU', 'Cuba'), ('CV', 'Cabo Verde'),
    ('CW', 'Curacao'), ('CX', 'Christmas Island'), ('CY', 'Cyprus'), ('CZ', 'Czechia'),
    ('DE', 'Germany'), ('DJ', 'Djibouti'), ('DK', 'Denmark'), ('DM', 'Dominica'),
    ('DO', 'Dominican Republic'), ('DZ', 'Algeria'), ('EC', 'Ecuador'), ('EE', 'Estonia'),
    ('EG', 'Egypt'), ('EH', 'Western Sahara'), ('ER', 'Eritrea'), ('ES', 'Spain'),
    ('ET', 'Ethiopia'), ('FI', 'Finland'), ('FJ', 'Fiji'), ('FK', 'Falkland Islands (Malvinas)'),
    ('FM', 'Micronesia'), ('FO', 'Faroe Islands'), ('FR', 'France'), ('GA', 'Gabon'),
    ('GB', 'United Kingdom'), ('GD', 'Grenada'), ('GE', 'Georgia'), ('GF', 'French Guiana'),
    ('GG', 'Guernsey'), ('GH', 'Ghana'), ('GI', 'Gibraltar'), ('GL', 'Greenland'),
    ('GM', 'Gambia'), ('GN', 'Guinea'), ('GP', 'Guadeloupe'), ('GQ', 'Equatorial Guinea'),
    ('GR', 'Greece'), ('GS', 'South Georgia and the South Sandwich Islands'), ('GT', 'Guatemala'), ('GU', 'Guam'),
    ('GW', 'Guinea-Bissau'), ('GY', 'Guyana'), ('HK', 'Hong Kong'), ('HM', 'Heard Island and McDonald Islands'),
    ('HN', 'Honduras'), ('HR', 'Croatia'), ('HT', 'Haiti'), ('HU', 'Hungary'),
    ('ID', 'Indonesia'), ('IE', 'Ireland'), ('IL', 'Israel'), ('IM', 'Isle of Man'),
    ('IN', 'India'), ('IO', 'British Indian Ocean Territory'), ('IQ', 'Iraq'), ('IR', 'Iran'),
    ('IS', 'Iceland'), ('IT', 'Italy'), ('JE', 'Jersey'), ('JM', 'Jamaica'),
    ('JO', 'Jordan'), ('JP', 'Japan'), ('KE', 'Kenya'), ('KG', 'Kyrgyzstan'),
    ('KH', 'Cambodia'), ('KI', 'Kiribati'), ('KM', 'Comoros'), ('KN', 'Saint Kitts and Nevis'),
    ('KP', 'Korea, Democratic People''s Republic of'), ('KR', 'Korea, Republic of'), ('KW', 'Kuwait'), ('KY', 'Cayman Islands'),
    ('KZ', 'Kazakhstan'), ('LA', 'Lao People''s Democratic Republic'), ('LB', 'Lebanon'), ('LC', 'Saint Lucia'),
    ('LI', 'Liechtenstein'), ('LK', 'Sri Lanka'), ('LR', 'Liberia'), ('LS', 'Lesotho'),
    ('LT', 'Lithuania'), ('LU', 'Luxembourg'), ('LV', 'Latvia'), ('LY', 'Libya'),
    ('MA', 'Morocco'), ('MC', 'Monaco'), ('MD', 'Moldova'), ('ME', 'Montenegro'),
    ('MF', 'Saint Martin (French part)'), ('MG', 'Madagascar'), ('MH', 'Marshall Islands'), ('MK', 'North Macedonia'),
    ('ML', 'Mali'), ('MM', 'Myanmar'), ('MN', 'Mongolia'), ('MO', 'Macao'),
    ('MP', 'Northern Mariana Islands'), ('MQ', 'Martinique'), ('MR', 'Mauritania'), ('MS', 'Montserrat'),
    ('MT', 'Malta'), ('MU', 'Mauritius'), ('MV', 'Maldives'), ('MW', 'Malawi'),
    ('MX', 'Mexico'), ('MY', 'Malaysia'), ('MZ', 'Mozambique'), ('NA', 'Namibia'),
    ('NC', 'New Caledonia'), ('NE', 'Niger'), ('NF', 'Norfolk Island'), ('NG', 'Nigeria'),
    ('NI', 'Nicaragua'), ('NL', 'Netherlands'), ('NO', 'Norway'), ('NP', 'Nepal'),
    ('NR', 'Nauru'), ('NU', 'Niue'), ('NZ', 'New Zealand'), ('OM', 'Oman'),
    ('PA', 'Panama'), ('PE', 'Peru'), ('PF', 'French Polynesia'), ('PG', 'Papua New Guinea'),
    ('PH', 'Philippines'), ('PK', 'Pakistan'), ('PL', 'Poland'), ('PM', 'Saint Pierre and Miquelon'),
    ('PN', 'Pitcairn'), ('PR', 'Puerto Rico'), ('PS', 'Palestine, State of'), ('PT', 'Portugal'),
    ('PW', 'Palau'), ('PY', 'Paraguay'), ('QA', 'Qatar'), ('RE', 'Reunion'),
    ('RO', 'Romania'), ('RS', 'Serbia'), ('RU', 'Russian Federation'), ('RW', 'Rwanda'),
    ('SA', 'Saudi Arabia'), ('SB', 'Solomon Islands'), ('SC', 'Seychelles'), ('SD', 'Sudan'),
    ('SE', 'Sweden'), ('SG', 'Singapore'), ('SH', 'Saint Helena, Ascension and Tristan da Cunha'), ('SI', 'Slovenia'),
    ('SJ', 'Svalbard and Jan Mayen'), ('SK', 'Slovakia'), ('SL', 'Sierra Leone'), ('SM', 'San Marino'),
    ('SN', 'Senegal'), ('SO', 'Somalia'), ('SR', 'Suriname'), ('SS', 'South Sudan'),
    ('ST', 'Sao Tome and Principe'), ('SV', 'El Salvador'), ('SX', 'Sint Maarten (Dutch part)'), ('SY', 'Syrian Arab Republic'),
    ('SZ', 'Eswatini'), ('TC', 'Turks and Caicos Islands'), ('TD', 'Chad'), ('TF', 'French Southern Territories'),
    ('TG', 'Togo'), ('TH', 'Thailand'), ('TJ', 'Tajikistan'), ('TK', 'Tokelau'),
    ('TL', 'Timor-Leste'), ('TM', 'Turkmenistan'), ('TN', 'Tunisia'), ('TO', 'Tonga'),
    ('TR', 'Turkiye'), ('TT', 'Trinidad and Tobago'), ('TV', 'Tuvalu'), ('TW', 'Taiwan'),
    ('TZ', 'Tanzania'), ('UA', 'Ukraine'), ('UG', 'Uganda'), ('UM', 'United States Minor Outlying Islands'),
    ('US', 'United States'), ('UY', 'Uruguay'), ('UZ', 'Uzbekistan'), ('VA', 'Holy See'),
    ('VC', 'Saint Vincent and the Grenadines'), ('VE', 'Venezuela'), ('VG', 'Virgin Islands (British)'), ('VI', 'Virgin Islands (U.S.)'),
    ('VN', 'Viet Nam'), ('VU', 'Vanuatu'), ('WF', 'Wallis and Futuna'), ('WS', 'Samoa'),
    ('YE', 'Yemen'), ('YT', 'Mayotte'), ('ZA', 'South Africa'), ('ZM', 'Zambia'),
    ('ZW', 'Zimbabwe')
) c ("Code", "Name");
INSERT INTO "process"."OpportunityStage" ("Id", "Name", "SortOrder", "Kind", "DefaultProbability", "IsDeleted", "CreatedAt")
SELECT gen_random_uuid(), s."Name", s."SortOrder", s."Kind", s."DefaultProbability", FALSE, (now() AT TIME ZONE 'utc') FROM (VALUES
    ('Prospecting', 1, 'Open', 10), ('Qualification', 2, 'Open', 20), ('Proposal', 3, 'Open', 50),
    ('Negotiation', 4, 'Open', 80), ('Won', 5, 'Won', 100), ('Lost', 6, 'Lost', 0)
) s ("Name", "SortOrder", "Kind", "DefaultProbability");
INSERT INTO "process"."LeadSource" ("Id", "Name", "IsDeleted", "CreatedAt")
SELECT gen_random_uuid(), s."Name", FALSE, (now() AT TIME ZONE 'utc') FROM (VALUES ('Web'), ('Referral'), ('Trade show'), ('Phone'), ('Email'), ('Partner'), ('Other')) s ("Name");
INSERT INTO "process"."OpportunityLostReason" ("Id", "Name", "IsDeleted", "CreatedAt")
SELECT gen_random_uuid(), s."Name", FALSE, (now() AT TIME ZONE 'utc') FROM (VALUES ('Price'), ('Competitor'), ('No budget'), ('No decision'), ('Timing'), ('Other')) s ("Name");
INSERT INTO "process"."ActivityType" ("Id", "Name", "IsDeleted", "CreatedAt")
SELECT gen_random_uuid(), t."Name", FALSE, (now() AT TIME ZONE 'utc') FROM (VALUES ('Call'), ('Visit'), ('Email'), ('Note'), ('Task')) t ("Name");

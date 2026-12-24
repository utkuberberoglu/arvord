/* Inventory: parties and addresses (user decisions 2026-10-26). The core has just made process.Country, process.Currency,
   process.Contact, process.CompanyContact (a person at a company: title, primary, left), process.CompanyAddress (a company's
   billing / shipping / other addresses) and the new columns: Address.Region and Address.CountryId (instead of the text
   Address.Country), Company.IsOwnCompany (our own company is a company row too), TaxOffice, Website, OwnerUserId,
   PaymentDays, PriceListId, ParentCompanyId. Here, on every database:
   1. currencies: decimals 0-4, exactly one default; the first ones when there are none - USD (the default), EUR, TRY, CNY;
   2. countries: the whole ISO 3166-1 list when there is none (names in ASCII);
   3. an address's country is a row: a text that names no country stops this file; the text column goes;
   4. a company is a customer, a supplier or our own (exactly one own); its payment days are not negative; it is not its
      own group company; the default the core gave IsOwnCompany on a table with rows goes (a new installation has none);
   5. a person once per company, one primary among those still there; (CompanyId, ContactId) is the key documents point to
      (made here: the core would make it only after this file, and 0027 needs it);
   6. a company address's kind is Billing, Shipping or Other, one default per company and kind.
   No number changes. Runs once. */

-- 1. currencies
IF OBJECT_ID(N'process.CK_Currency_Decimals', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Currency ADD CONSTRAINT CK_Currency_Decimals CHECK (Decimals BETWEEN 0 AND 4)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_Currency_Default' AND object_id = OBJECT_ID(N'process.Currency'))
    EXEC (N'CREATE UNIQUE INDEX UQ_Currency_Default ON process.Currency (IsDefault) WHERE IsDefault = 1 AND IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM process.Currency)
    INSERT INTO process.Currency (Id, Code, Name, Symbol, Decimals, IsDefault, IsDeleted, CreatedAt)
    SELECT NEWID(), N'USD', N'US Dollar', N'$', 2, 1, 0, SYSUTCDATETIME() UNION ALL
    SELECT NEWID(), N'EUR', N'Euro', NCHAR(8364), 2, 0, 0, SYSUTCDATETIME() UNION ALL
    SELECT NEWID(), N'TRY', N'Turkish Lira', NCHAR(8378), 2, 0, 0, SYSUTCDATETIME() UNION ALL
    SELECT NEWID(), N'CNY', N'Chinese Yuan', NCHAR(165), 2, 0, 0, SYSUTCDATETIME();

-- 2. countries (ISO 3166-1 alpha-2)
IF NOT EXISTS (SELECT 1 FROM process.Country)
    INSERT INTO process.Country (Id, Code, Name)
    SELECT NEWID(), c.Code, c.Name FROM (VALUES
        (N'AD', N'Andorra'), (N'AE', N'United Arab Emirates'), (N'AF', N'Afghanistan'), (N'AG', N'Antigua and Barbuda'),
        (N'AI', N'Anguilla'), (N'AL', N'Albania'), (N'AM', N'Armenia'), (N'AO', N'Angola'),
        (N'AQ', N'Antarctica'), (N'AR', N'Argentina'), (N'AS', N'American Samoa'), (N'AT', N'Austria'),
        (N'AU', N'Australia'), (N'AW', N'Aruba'), (N'AX', N'Aland Islands'), (N'AZ', N'Azerbaijan'),
        (N'BA', N'Bosnia and Herzegovina'), (N'BB', N'Barbados'), (N'BD', N'Bangladesh'), (N'BE', N'Belgium'),
        (N'BF', N'Burkina Faso'), (N'BG', N'Bulgaria'), (N'BH', N'Bahrain'), (N'BI', N'Burundi'),
        (N'BJ', N'Benin'), (N'BL', N'Saint Barthelemy'), (N'BM', N'Bermuda'), (N'BN', N'Brunei Darussalam'),
        (N'BO', N'Bolivia'), (N'BQ', N'Bonaire, Sint Eustatius and Saba'), (N'BR', N'Brazil'), (N'BS', N'Bahamas'),
        (N'BT', N'Bhutan'), (N'BV', N'Bouvet Island'), (N'BW', N'Botswana'), (N'BY', N'Belarus'),
        (N'BZ', N'Belize'), (N'CA', N'Canada'), (N'CC', N'Cocos (Keeling) Islands'), (N'CD', N'Congo, Democratic Republic of the'),
        (N'CF', N'Central African Republic'), (N'CG', N'Congo'), (N'CH', N'Switzerland'), (N'CI', N'Cote d''Ivoire'),
        (N'CK', N'Cook Islands'), (N'CL', N'Chile'), (N'CM', N'Cameroon'), (N'CN', N'China'),
        (N'CO', N'Colombia'), (N'CR', N'Costa Rica'), (N'CU', N'Cuba'), (N'CV', N'Cabo Verde'),
        (N'CW', N'Curacao'), (N'CX', N'Christmas Island'), (N'CY', N'Cyprus'), (N'CZ', N'Czechia'),
        (N'DE', N'Germany'), (N'DJ', N'Djibouti'), (N'DK', N'Denmark'), (N'DM', N'Dominica'),
        (N'DO', N'Dominican Republic'), (N'DZ', N'Algeria'), (N'EC', N'Ecuador'), (N'EE', N'Estonia'),
        (N'EG', N'Egypt'), (N'EH', N'Western Sahara'), (N'ER', N'Eritrea'), (N'ES', N'Spain'),
        (N'ET', N'Ethiopia'), (N'FI', N'Finland'), (N'FJ', N'Fiji'), (N'FK', N'Falkland Islands (Malvinas)'),
        (N'FM', N'Micronesia'), (N'FO', N'Faroe Islands'), (N'FR', N'France'), (N'GA', N'Gabon'),
        (N'GB', N'United Kingdom'), (N'GD', N'Grenada'), (N'GE', N'Georgia'), (N'GF', N'French Guiana'),
        (N'GG', N'Guernsey'), (N'GH', N'Ghana'), (N'GI', N'Gibraltar'), (N'GL', N'Greenland'),
        (N'GM', N'Gambia'), (N'GN', N'Guinea'), (N'GP', N'Guadeloupe'), (N'GQ', N'Equatorial Guinea'),
        (N'GR', N'Greece'), (N'GS', N'South Georgia and the South Sandwich Islands'), (N'GT', N'Guatemala'), (N'GU', N'Guam'),
        (N'GW', N'Guinea-Bissau'), (N'GY', N'Guyana'), (N'HK', N'Hong Kong'), (N'HM', N'Heard Island and McDonald Islands'),
        (N'HN', N'Honduras'), (N'HR', N'Croatia'), (N'HT', N'Haiti'), (N'HU', N'Hungary'),
        (N'ID', N'Indonesia'), (N'IE', N'Ireland'), (N'IL', N'Israel'), (N'IM', N'Isle of Man'),
        (N'IN', N'India'), (N'IO', N'British Indian Ocean Territory'), (N'IQ', N'Iraq'), (N'IR', N'Iran'),
        (N'IS', N'Iceland'), (N'IT', N'Italy'), (N'JE', N'Jersey'), (N'JM', N'Jamaica'),
        (N'JO', N'Jordan'), (N'JP', N'Japan'), (N'KE', N'Kenya'), (N'KG', N'Kyrgyzstan'),
        (N'KH', N'Cambodia'), (N'KI', N'Kiribati'), (N'KM', N'Comoros'), (N'KN', N'Saint Kitts and Nevis'),
        (N'KP', N'Korea, Democratic People''s Republic of'), (N'KR', N'Korea, Republic of'), (N'KW', N'Kuwait'), (N'KY', N'Cayman Islands'),
        (N'KZ', N'Kazakhstan'), (N'LA', N'Lao People''s Democratic Republic'), (N'LB', N'Lebanon'), (N'LC', N'Saint Lucia'),
        (N'LI', N'Liechtenstein'), (N'LK', N'Sri Lanka'), (N'LR', N'Liberia'), (N'LS', N'Lesotho'),
        (N'LT', N'Lithuania'), (N'LU', N'Luxembourg'), (N'LV', N'Latvia'), (N'LY', N'Libya'),
        (N'MA', N'Morocco'), (N'MC', N'Monaco'), (N'MD', N'Moldova'), (N'ME', N'Montenegro'),
        (N'MF', N'Saint Martin (French part)'), (N'MG', N'Madagascar'), (N'MH', N'Marshall Islands'), (N'MK', N'North Macedonia'),
        (N'ML', N'Mali'), (N'MM', N'Myanmar'), (N'MN', N'Mongolia'), (N'MO', N'Macao'),
        (N'MP', N'Northern Mariana Islands'), (N'MQ', N'Martinique'), (N'MR', N'Mauritania'), (N'MS', N'Montserrat'),
        (N'MT', N'Malta'), (N'MU', N'Mauritius'), (N'MV', N'Maldives'), (N'MW', N'Malawi'),
        (N'MX', N'Mexico'), (N'MY', N'Malaysia'), (N'MZ', N'Mozambique'), (N'NA', N'Namibia'),
        (N'NC', N'New Caledonia'), (N'NE', N'Niger'), (N'NF', N'Norfolk Island'), (N'NG', N'Nigeria'),
        (N'NI', N'Nicaragua'), (N'NL', N'Netherlands'), (N'NO', N'Norway'), (N'NP', N'Nepal'),
        (N'NR', N'Nauru'), (N'NU', N'Niue'), (N'NZ', N'New Zealand'), (N'OM', N'Oman'),
        (N'PA', N'Panama'), (N'PE', N'Peru'), (N'PF', N'French Polynesia'), (N'PG', N'Papua New Guinea'),
        (N'PH', N'Philippines'), (N'PK', N'Pakistan'), (N'PL', N'Poland'), (N'PM', N'Saint Pierre and Miquelon'),
        (N'PN', N'Pitcairn'), (N'PR', N'Puerto Rico'), (N'PS', N'Palestine, State of'), (N'PT', N'Portugal'),
        (N'PW', N'Palau'), (N'PY', N'Paraguay'), (N'QA', N'Qatar'), (N'RE', N'Reunion'),
        (N'RO', N'Romania'), (N'RS', N'Serbia'), (N'RU', N'Russian Federation'), (N'RW', N'Rwanda'),
        (N'SA', N'Saudi Arabia'), (N'SB', N'Solomon Islands'), (N'SC', N'Seychelles'), (N'SD', N'Sudan'),
        (N'SE', N'Sweden'), (N'SG', N'Singapore'), (N'SH', N'Saint Helena, Ascension and Tristan da Cunha'), (N'SI', N'Slovenia'),
        (N'SJ', N'Svalbard and Jan Mayen'), (N'SK', N'Slovakia'), (N'SL', N'Sierra Leone'), (N'SM', N'San Marino'),
        (N'SN', N'Senegal'), (N'SO', N'Somalia'), (N'SR', N'Suriname'), (N'SS', N'South Sudan'),
        (N'ST', N'Sao Tome and Principe'), (N'SV', N'El Salvador'), (N'SX', N'Sint Maarten (Dutch part)'), (N'SY', N'Syrian Arab Republic'),
        (N'SZ', N'Eswatini'), (N'TC', N'Turks and Caicos Islands'), (N'TD', N'Chad'), (N'TF', N'French Southern Territories'),
        (N'TG', N'Togo'), (N'TH', N'Thailand'), (N'TJ', N'Tajikistan'), (N'TK', N'Tokelau'),
        (N'TL', N'Timor-Leste'), (N'TM', N'Turkmenistan'), (N'TN', N'Tunisia'), (N'TO', N'Tonga'),
        (N'TR', N'Turkiye'), (N'TT', N'Trinidad and Tobago'), (N'TV', N'Tuvalu'), (N'TW', N'Taiwan'),
        (N'TZ', N'Tanzania'), (N'UA', N'Ukraine'), (N'UG', N'Uganda'), (N'UM', N'United States Minor Outlying Islands'),
        (N'US', N'United States'), (N'UY', N'Uruguay'), (N'UZ', N'Uzbekistan'), (N'VA', N'Holy See'),
        (N'VC', N'Saint Vincent and the Grenadines'), (N'VE', N'Venezuela'), (N'VG', N'Virgin Islands (British)'), (N'VI', N'Virgin Islands (U.S.)'),
        (N'VN', N'Viet Nam'), (N'VU', N'Vanuatu'), (N'WF', N'Wallis and Futuna'), (N'WS', N'Samoa'),
        (N'YE', N'Yemen'), (N'YT', N'Mayotte'), (N'ZA', N'South Africa'), (N'ZM', N'Zambia'),
        (N'ZW', N'Zimbabwe')
    ) c (Code, Name);

-- 3. an address's country is a row
IF COL_LENGTH('process.Address', 'Country') IS NOT NULL
BEGIN
    EXEC (N'UPDATE a SET CountryId = c.Id
            FROM process.Address a
            JOIN process.Country c ON c.Code = LTRIM(RTRIM(a.Country)) OR c.Name = LTRIM(RTRIM(a.Country))
            WHERE a.CountryId IS NULL');
    DECLARE @missing int;
    EXEC sp_executesql N'SELECT @n = COUNT(*) FROM process.Address WHERE CountryId IS NULL', N'@n int OUTPUT', @n = @missing OUTPUT;
    IF @missing > 0
        THROW 50001, N'Inventory 0026: some addresses name no country of the ISO list (Address.Country); correct them first.', 1;

    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop += N'ALTER TABLE process.Address DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; '
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID(N'process.Address') AND COL_NAME(d.parent_object_id, d.parent_column_id) = N'Country';
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'process.Address') AND name = N'CountryId' AND is_nullable = 1)
    BEGIN
        SELECT @drop += N'ALTER TABLE process.Address DROP CONSTRAINT ' + QUOTENAME(fk.name) + N'; '
        FROM sys.foreign_keys fk
        WHERE fk.parent_object_id = OBJECT_ID(N'process.Address')
          AND EXISTS (SELECT 1 FROM sys.foreign_key_columns c WHERE c.constraint_object_id = fk.object_id
                      AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'CountryId');
        SELECT @drop += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON process.Address; '
        FROM sys.indexes i
        WHERE i.object_id = OBJECT_ID(N'process.Address') AND i.is_primary_key = 0 AND i.name IS NOT NULL
          AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                      AND COL_NAME(ic.object_id, ic.column_id) = N'CountryId');
        SET @drop += N'ALTER TABLE process.Address ALTER COLUMN CountryId uniqueidentifier NOT NULL; ';
    END
    EXEC (@drop);
    EXEC (N'ALTER TABLE process.Address DROP COLUMN Country');
END

-- 4. companies
IF OBJECT_ID(N'process.DF_Company_IsOwnCompany', N'D') IS NOT NULL
    ALTER TABLE process.Company DROP CONSTRAINT DF_Company_IsOwnCompany;
IF OBJECT_ID(N'process.CK_Company_Kind', N'C') IS NOT NULL
    ALTER TABLE process.Company DROP CONSTRAINT CK_Company_Kind;
EXEC (N'ALTER TABLE process.Company ADD CONSTRAINT CK_Company_Kind CHECK (IsCustomer = 1 OR IsSupplier = 1 OR IsOwnCompany = 1)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_Company_OwnCompany' AND object_id = OBJECT_ID(N'process.Company'))
    EXEC (N'CREATE UNIQUE INDEX UQ_Company_OwnCompany ON process.Company (IsOwnCompany) WHERE IsOwnCompany = 1 AND IsDeleted = 0');
IF OBJECT_ID(N'process.CK_Company_PaymentDays', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Company ADD CONSTRAINT CK_Company_PaymentDays CHECK (PaymentDays IS NULL OR PaymentDays >= 0)');
IF OBJECT_ID(N'process.CK_Company_Parent', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Company ADD CONSTRAINT CK_Company_Parent CHECK (ParentCompanyId IS NULL OR ParentCompanyId <> Id)');

-- 5. people at companies
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_CompanyContact_CompanyId_ContactId' AND object_id = OBJECT_ID(N'process.CompanyContact'))
    EXEC (N'CREATE UNIQUE INDEX UQ_CompanyContact_CompanyId_ContactId ON process.CompanyContact (CompanyId, ContactId)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_CompanyContact_Primary' AND object_id = OBJECT_ID(N'process.CompanyContact'))
    EXEC (N'CREATE UNIQUE INDEX UQ_CompanyContact_Primary ON process.CompanyContact (CompanyId) WHERE IsPrimary = 1 AND LeftAt IS NULL');

-- 6. company addresses
IF OBJECT_ID(N'process.CK_CompanyAddress_Kind', N'C') IS NULL
    EXEC (N'ALTER TABLE process.CompanyAddress ADD CONSTRAINT CK_CompanyAddress_Kind CHECK (Kind IN (N''Billing'', N''Shipping'', N''Other''))');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_CompanyAddress_Default' AND object_id = OBJECT_ID(N'process.CompanyAddress'))
    EXEC (N'CREATE UNIQUE INDEX UQ_CompanyAddress_Default ON process.CompanyAddress (CompanyId, Kind) WHERE IsDefault = 1');

-- The first leave types; which ones there are is the company's own (IsDeleted takes one out of use).
INSERT INTO "process"."LeaveRequest_LeaveType" ("Id", "Name", "IsDeleted", "CreatedAt") VALUES
    ('8ed5e6de-1306-49b6-8f89-6392146c0abf', 'Annual leave', '0', '2026-12-24 00:00:00'),
    ('471753e9-6735-44ce-b160-c8c55a02130c', 'Sick leave', '0', '2026-12-24 00:00:00'),
    ('1e961a9b-1ea2-4744-8f33-70daee0f3a7a', 'Unpaid leave', '0', '2026-12-24 00:00:00'),
    ('816908bc-2cb8-4b5d-b85f-7a62ef817232', 'Marriage leave', '0', '2026-12-24 00:00:00'),
    ('9d255959-dc9c-43e5-9e5d-e5a6b6a5bf14', 'Bereavement leave', '0', '2026-12-24 00:00:00');

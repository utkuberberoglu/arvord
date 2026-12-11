using App.Processes.Inventory;
using App.Processes.StockCount;
using App.Sdk;

namespace App.Processes.Warehouses
{
    public sealed partial class WarehousesProcess
    {
        // The warehouse name's column length (an address's are the Address model's own).
        private const int NameLength = 200;

        /// <summary>
        /// "warehouse" on the page (read only): what the dialog opens with. Args: id - the warehouse to edit (none: a new one).
        /// Its values for the dialog's fields; Default: the default warehouse's name now (the sentence under the box says ticking
        /// moves the default here); Problem: why it cannot be removed from use (RemoveFromUse.WarehouseProblem - the line says why
        /// and there is no box) or, when it can go, the confirmation's sentence (Confirm); a new warehouse has nothing to remove.
        /// </summary>
        [Command("warehouse", ReadOnly = true)]
        public object OpenWarehouse(CommandRequest<WarehousesFormData> request)
        {
            var data = request.Context.Data;
            var main = WarehouseStock.DefaultId(data);
            var mainName = main is Guid id ? data.Query<Warehouse>().Where(w => w.Id == id).Select(w => w.Name).FirstOrDefault() : null;
            if (request.Arg<Guid?>("id") is not Guid chosen || data.Query<Warehouse>().FirstOrDefault(w => w.Id == chosen && !w.IsDeleted) is not { } warehouse)
                return new { Found = false, Default = mainName, IsDefault = main is null };
            var type = data.Query<WarehouseType>().Where(t => t.Id == warehouse.WarehouseTypeId).Select(t => t.Name).FirstOrDefault();
            var address = warehouse.AddressId is Guid at ? data.Query<Address>().FirstOrDefault(a => a.Id == at) : null;
            var country = address is null ? null : data.Query<Country>().Where(c => c.Id == address.CountryId).Select(c => c.Name).FirstOrDefault();
            return new
            {
                Found = true,
                warehouse.Id,
                warehouse.Name,
                Type = type,
                warehouse.IsDefault,
                Street = address?.AddressLine,
                City = address?.City,
                PostalCode = address?.PostalCode,
                Region = address?.Region,
                Country = country,
                Default = mainName,
                Problem = RemoveFromUse.WarehouseProblem(request.Context, warehouse.Id, CountSheets.TemplateId),
                Confirm = $"Remove {warehouse.Name} from use? Nothing is kept there. Removed, it can't be chosen for new work any more; its counts and history stay."
            };
        }

        /// <summary>
        /// "save" on the page: the dialog's warehouse. Args: id (none: a new one), remove (true only after the page's
        /// confirmation). Name unique among the warehouses in use; a type in use; ticking Default moves the default here (there
        /// is always exactly one: the default cannot be unticked - another is made the default instead; not while productions
        /// hold parts set aside, RemoveFromUse.DefaultChangeProblem); an address, when any
        /// part of it is given, with its country - a changed address is a new row (an address row never changes). Remove from
        /// use only when RemoveFromUse.WarehouseProblem lets it. Answers the sentence the page shows.
        /// </summary>
        [Command("save")]
        public CommandResult Save(CommandRequest<WarehousesFormData> request)
        {
            var form = request.Form;
            var data = request.Context.Data;
            var set = data.Set<Warehouse>();
            data.Lock("inventory:stock"); // where stock goes when no warehouse is named: changed one at a time with the stock
            var id = request.Arg<Guid?>("id");
            var warehouse = id is Guid chosen ? data.Query<Warehouse>().FirstOrDefault(w => w.Id == chosen && !w.IsDeleted) : null;
            if (id is not null && warehouse is null)
                return CommandResult.Fail("This warehouse is no longer in use; close the dialog and look at the list again.");

            if (request.Arg<bool>("remove"))
            {
                if (warehouse is null)
                    return CommandResult.Fail("A new warehouse has nothing to remove.");
                if (RemoveFromUse.WarehouseProblem(request.Context, warehouse.Id, CountSheets.TemplateId) is string problem)
                    return CommandResult.Fail(problem);
                warehouse.IsDeleted = true;
                set.Update(warehouse);
                return CommandResult.Ok($"{warehouse.Name} is removed from use.");
            }

            var name = form.WarehouseName?.Trim() ?? "";
            if (name.Length == 0)
                return CommandResult.Fail("Give the warehouse a name.");
            if (name.Length > NameLength)
                return CommandResult.Fail($"A warehouse's name is at most {NameLength} characters.");
            var self = warehouse?.Id ?? Guid.Empty;
            if (data.Query<Warehouse>().Any(w => !w.IsDeleted && w.Name == name && w.Id != self))
                return CommandResult.Fail($"Another warehouse is called {name}; give this one another name.");
            var typeName = form.WarehouseType?.Trim() ?? "";
            var type = data.Query<WarehouseType>().FirstOrDefault(t => !t.IsDeleted && t.Name == typeName);
            if (type is null)
                return CommandResult.Fail(typeName.Length == 0 ? "Choose the warehouse's type." : $"There is no warehouse type \"{typeName}\"; choose one from the list.");
            var (addressId, addressProblem) = AddressOf(data, form, warehouse?.AddressId);
            if (addressProblem is not null)
                return CommandResult.Fail(addressProblem);

            var makeDefault = form.IsDefault == true;
            if (warehouse is { IsDefault: true } && !makeDefault)
                return CommandResult.Fail($"{warehouse.Name} is the default warehouse: tick Default warehouse on another one to move the default there.");
            if (makeDefault && warehouse is not { IsDefault: true })
            {
                if (RemoveFromUse.DefaultChangeProblem(request.Context) is string busy)
                    return CommandResult.Fail(busy);
                foreach (var other in data.Query<Warehouse>().Where(w => w.IsDefault && !w.IsDeleted).ToList())
                {
                    other.IsDefault = false;
                    set.Update(other);
                }
            }

            var added = warehouse is null;
            warehouse ??= new Warehouse();
            warehouse.Name = name;
            warehouse.WarehouseTypeId = type.Id;
            warehouse.AddressId = addressId;
            warehouse.IsDefault = makeDefault || (added && WarehouseStock.DefaultId(data) is null);
            if (added)
                set.Add(warehouse);
            else
                set.Update(warehouse);
            return CommandResult.Ok(added ? $"{name} is added." : $"{name} is saved.");
        }

        // The address the dialog shows: none when every part is empty; the warehouse's own row when nothing changed; else a new
        // row (an address row never changes - what pointed to the old one keeps it). Its country by name or ISO code.
        private static (Guid? Id, string? Problem) AddressOf(IProcessData data, WarehousesFormData form, Guid? current)
        {
            static string? Part(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            var street = Part(form.Street);
            var city = Part(form.City);
            var postcode = Part(form.PostalCode);
            var region = Part(form.Region);
            var countryText = Part(form.Country);
            if (street is null && city is null && postcode is null && region is null && countryText is null)
                return (null, null);
            if (countryText is null)
                return (null, "Choose the address's country.");
            if ((street?.Length ?? 0) > Address.LineLength || (city?.Length ?? 0) > Address.PlaceLength || (region?.Length ?? 0) > Address.PlaceLength
                || (postcode?.Length ?? 0) > Address.PostalCodeLength)
                return (null, $"The address is too long: street at most {Address.LineLength}, city and region {Address.PlaceLength}, postcode {Address.PostalCodeLength} characters.");
            var country = data.Query<Country>().FirstOrDefault(c => c.Name == countryText || c.Code == countryText);
            if (country is null)
                return (null, $"There is no country \"{countryText}\"; choose one from the list.");
            if (current is Guid at && data.Query<Address>().FirstOrDefault(a => a.Id == at) is { } old
                && old.AddressLine == (street ?? "") && old.City == city && old.PostalCode == postcode && old.Region == region
                && old.CountryId == country.Id && old.District is null)
                return (old.Id, null);
            return (data.Set<Address>().Add(new Address
            {
                AddressLine = street ?? "",
                City = city,
                PostalCode = postcode,
                Region = region,
                CountryId = country.Id
            }).Id, null);
        }
    }
}

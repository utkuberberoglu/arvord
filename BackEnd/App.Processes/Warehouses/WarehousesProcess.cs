using App.Sdk;

namespace App.Processes.Warehouses
{
    /// <summary>
    /// "Warehouses" (inventory and trade package; EXPERIENCE.md "Warehouses"): a report in the Products menu - the warehouses
    /// in use with their last count's state; a row opens onto that warehouse's counts (a table of their own); Count starts a
    /// count of every item kept there; Edit and "New warehouse" open the page's dialog (name, type, default, address, remove
    /// from use), saved by the page's "save" command (as Companies' Save). Its form is the Find row and the dialog's fields;
    /// Warehouse is the one a row's Edit opens (the dialog opens by itself when the page comes with it filled). No behaviour
    /// by warehouse type (user decision 2026-10-23). Commands/ the list, the dialog's values and Save, Fields/ the choices.
    /// </summary>
    [Process("22bbebc4-5c39-45e3-b76e-0493610be6ba")]
    public sealed partial class WarehousesProcess : ProcessDefinition<WarehousesFormData>
    {
    }
}

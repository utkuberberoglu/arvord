using App.Application.Features.Processes;
using App.Persistence.Engines;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Linq.Expressions;
using System.Reflection;

namespace App.Persistence.ProcessData
{
    /// <summary>
    /// EF's view of the process data models (SDK 1.17, user decision 2026-11-27: process code reads its models as Entity
    /// Framework reads them - navigations in a query, Include). It only reads: the tables are made by ProcessDataStore (never
    /// by EF's migrations) and written by its data sets. It runs on the product's own connection and transaction
    /// (ProcessQueries), so a query sees what the call wrote and joins with the product tables (ProductTables).
    /// </summary>
    public sealed class ProcessDataContext(DbContextOptions<ProcessDataContext> options, ProcessModelMap dataModel, DatabaseEngine engine) : DbContext(options)
    {
        public ProcessModelMap DataModel { get; } = dataModel;

        protected override void OnModelCreating(ModelBuilder modelBuilder) => DataModel.Map(modelBuilder, engine);

        /// <summary>
        /// Connects the SDK's Include (App.Sdk.DataQueries) to EF's, once when the product starts: process code never sees EF,
        /// so an EF update never changes its code.
        /// </summary>
        public static void ConnectIncludes()
        {
            App.Sdk.DataQueries.IncludeNavigation = (source, navigation) =>
                (IQueryable)EfIncludeNavigation.MakeGenericMethod(source.ElementType, navigation.ReturnType).Invoke(null, [source, navigation])!;
            App.Sdk.DataQueries.IncludePath = (source, path) =>
                (IQueryable)EfIncludePath.MakeGenericMethod(source.ElementType).Invoke(null, [source, path])!;
        }

        // EF's Include(query, x => x.Navigation) and Include(query, "Navigation.Next").
        private static readonly MethodInfo EfIncludeNavigation = typeof(EntityFrameworkQueryableExtensions).GetMethods()
            .Single(m => m.Name == nameof(EntityFrameworkQueryableExtensions.Include) && m.GetGenericArguments().Length == 2);

        private static readonly MethodInfo EfIncludePath = typeof(EntityFrameworkQueryableExtensions).GetMethods()
            .Single(m => m.Name == nameof(EntityFrameworkQueryableExtensions.Include) && m.GetGenericArguments().Length == 1
                && m.GetParameters()[1].ParameterType == typeof(string));
    }

    /// <summary>
    /// The models EF maps, each with its table (process.DataModels: the table a model's GUID owns, kept when the class is
    /// renamed). Its Key tells EF when the model changes - another compiled assembly (a development machine compiles the code
    /// as it is saved) or another table - so EF builds a model once per such set and keeps it.
    /// </summary>
    public sealed class ProcessModelMap
    {
        public ProcessModelMap(IReadOnlyList<(DataModelInfo Model, string Table)> models, string engine)
        {
            Models = models;
            Key = new ModelKey(engine, models.Select(m => (m.Model.Type, m.Table)).ToArray());
        }

        public IReadOnlyList<(DataModelInfo Model, string Table)> Models { get; }

        public object Key { get; }

        // Each model as it is in its table: the key, the columns as the store makes them (the engine's types, an enum by its
        // name), its navigations; everything else in the class is left out. Every relation between two models is EF's too,
        // with the key column the rule found (DataModels) and no cascade: a row others point to is never removed with them.
        internal void Map(ModelBuilder builder, DatabaseEngine engine)
        {
            foreach (var (model, table) in Models)
            {
                var entity = builder.Entity(model.Type);
                entity.ToTable(table, DataModels.Schema);
                entity.HasKey(model.Key.Name);
                entity.Property(model.Key.Name).HasColumnName(model.Key.Name).HasColumnType(engine.GuidType).ValueGeneratedNever();
                foreach (var column in model.Schema)
                {
                    var property = entity.Property(column.Name).HasColumnName(column.Name).HasColumnType(engine.ColumnType(column)).IsRequired(!column.IsNullable);
                    if (column.Type.IsEnum)
                        property.HasConversion<string>();
                }
                var mapped = new HashSet<string>(model.Schema.Select(c => c.Name).Concat(model.Navigations.Select(n => n.Name)).Append(model.Key.Name));
                foreach (var property in model.Type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => !mapped.Contains(p.Name)))
                    entity.Ignore(property.Name);
            }
            foreach (var (model, _) in Models)
                foreach (var reference in model.References.Where(r => Models.Any(m => m.Model.Type == r.Target)))
                    builder.Entity(model.Type)
                        .HasOne(reference.Target, reference.Navigation?.Name)
                        .WithMany(reference.Inverse?.Name)
                        .HasForeignKey(reference.Property.Name)
                        .IsRequired(!model.Schema.First(c => c.Property == reference.Property).IsNullable)
                        .OnDelete(DeleteBehavior.Restrict);
        }

        // Equal when the same engine maps the same classes to the same tables.
        private sealed class ModelKey(string engine, (Type Type, string Table)[] models)
        {
            private readonly string engine = engine;
            private readonly (Type Type, string Table)[] models = models;

            public override bool Equals(object? other) =>
                other is ModelKey key && key.engine == engine && key.models.SequenceEqual(models);

            public override int GetHashCode()
            {
                var hash = new HashCode();
                hash.Add(engine);
                foreach (var model in models)
                    hash.Add(model);
                return hash.ToHashCode();
            }
        }
    }

    /// <summary>EF keeps one model per set of process models (ProcessModelMap.Key), not one per context type.</summary>
    internal sealed class ProcessModelCacheKey : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) =>
            context is ProcessDataContext data ? (data.DataModel.Key, designTime) : (context.GetType(), designTime);
    }
}

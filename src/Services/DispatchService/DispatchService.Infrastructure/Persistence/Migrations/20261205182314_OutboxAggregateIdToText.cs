using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Ключ партиции <c>aggregate_id</c> становится строкой: у событий NSI это имя справочника
    /// (<c>scope</c>), у остальных — строковое представление uuid агрегата. См. ADR-019.
    /// </summary>
    public partial class OutboxAggregateIdToText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Явное USING: PostgreSQL не приводит uuid к строке автоматически при ALTER COLUMN.
            migrationBuilder.Sql(
                """ALTER TABLE outbox ALTER COLUMN aggregate_id TYPE character varying(128) USING aggregate_id::text;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Откат возможен, только пока в колонке лежат uuid: строковые ключи NSI (scope)
            // не приводятся к uuid.
            migrationBuilder.Sql(
                """ALTER TABLE outbox ALTER COLUMN aggregate_id TYPE uuid USING aggregate_id::uuid;""");
        }
    }
}

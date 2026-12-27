using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MoneySafety : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<string>(
                name: "BookingKey",
                schema: "finance",
                table: "WalletTransactions",
                type: "character varying(160)",
                maxLength: 160,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "AdminLogs",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    OldValue = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    NewValue = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReferenceType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ReferenceId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminLogs", x => x.Id);
                    table.CheckConstraint("CK_AdminLogs_Kind", "\"Kind\" IN ('setting_changed', 'charge_rule_changed', 'withdrawal_approved', 'withdrawal_rejected', 'withdrawal_paid', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'cash_netted', 'correction_asked', 'correction_done', 'correction_rejected', 'payment_confirmed', 'payment_rejected', 'refund_sent', 'refund_by_hand', 'complaint_decided', 'goods_loss_decided', 'coupon_saved', 'order_cancelled')");
                    table.ForeignKey(
                        name: "FK_AdminLogs_UserProfiles_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MoneyChecks",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StartedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Wallets = table.Column<int>(type: "integer", nullable: false),
                    Entries = table.Column<int>(type: "integer", nullable: false),
                    Orders = table.Column<int>(type: "integer", nullable: false),
                    DifferenceCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MoneyChecks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WalletCorrections",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    OwnerType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    BalanceChange = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CashInHandChange = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RequestedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WalletCorrections", x => x.Id);
                    table.CheckConstraint("CK_WalletCorrections_OwnerType", "\"OwnerType\" IN ('farmer', 'rider', 'platform', 'customer')");
                    table.CheckConstraint("CK_WalletCorrections_Status", "\"Status\" IN ('waiting', 'done', 'rejected')");
                    table.ForeignKey(
                        name: "FK_WalletCorrections_UserProfiles_DecidedBy",
                        column: x => x.DecidedBy,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WalletCorrections_UserProfiles_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WalletCorrections_UserProfiles_RequestedBy",
                        column: x => x.RequestedBy,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MoneyDifferences",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    MoneyCheckId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ReferenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Expected = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Found = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MoneyDifferences", x => x.Id);
                    table.CheckConstraint("CK_MoneyDifferences_Kind", "\"Kind\" IN ('wallet_balance', 'wallet_cash', 'order_parts', 'order_payment', 'shop_earning', 'rider_earning', 'delivery_cash', 'withdrawal', 'cash_deposit')");
                    table.ForeignKey(
                        name: "FK_MoneyDifferences_MoneyChecks_MoneyCheckId",
                        column: x => x.MoneyCheckId,
                        principalSchema: "finance",
                        principalTable: "MoneyChecks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[] { "Wallet.CorrectionSecondAdminFrom", "From this amount (BDT) a correction of a wallet needs a second super admin (0 = never)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1000", "decimal" });

            // BR-121: the key names the event. Older entries that share one event (two bonuses for one order) get a number; those without a
            // reference use their own id, in the reference too, so that every entry has one from now on.
            migrationBuilder.Sql("""
                UPDATE finance."WalletTransactions" SET "ReferenceType" = COALESCE("ReferenceType", 'Entry'), "ReferenceId" = "Id" WHERE "ReferenceId" IS NULL;
                UPDATE finance."WalletTransactions" t SET "BookingKey" = k.key
                FROM (SELECT "Id", "Type" || ':' || "ReferenceType" || ':' || "ReferenceId"::text
                             || CASE WHEN row_number() OVER w = 1 THEN '' ELSE ':' || (row_number() OVER w)::text END AS key
                      FROM finance."WalletTransactions" WINDOW w AS (PARTITION BY "WalletId", "Type", "ReferenceType", "ReferenceId" ORDER BY "OccurredAt", "Id")) k
                WHERE k."Id" = t."Id";
                ALTER TABLE finance."WalletTransactions" ALTER COLUMN "BookingKey" DROP DEFAULT;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_OccurredAt",
                schema: "finance",
                table: "WalletTransactions",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "UX_WalletTransactions_BookingKey",
                schema: "finance",
                table: "WalletTransactions",
                columns: new[] { "WalletId", "BookingKey" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered', 'goods_loss_paid', 'money_does_not_add_up', 'correction_to_check')");

            migrationBuilder.CreateIndex(
                name: "IX_AdminLogs_At",
                schema: "finance",
                table: "AdminLogs",
                column: "At");

            migrationBuilder.CreateIndex(
                name: "IX_AdminLogs_Kind_At",
                schema: "finance",
                table: "AdminLogs",
                columns: new[] { "Kind", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminLogs_UserId",
                schema: "finance",
                table: "AdminLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_MoneyChecks_CheckedAt",
                schema: "finance",
                table: "MoneyChecks",
                column: "CheckedAt");

            migrationBuilder.CreateIndex(
                name: "IX_MoneyDifferences_MoneyCheckId",
                schema: "finance",
                table: "MoneyDifferences",
                column: "MoneyCheckId");

            migrationBuilder.CreateIndex(
                name: "IX_WalletCorrections_DecidedBy",
                schema: "finance",
                table: "WalletCorrections",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_WalletCorrections_OwnerUserId",
                schema: "finance",
                table: "WalletCorrections",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WalletCorrections_RequestedBy",
                schema: "finance",
                table: "WalletCorrections",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_WalletCorrections_Status_CreatedDateTime",
                schema: "finance",
                table: "WalletCorrections",
                columns: new[] { "Status", "CreatedDateTime" });

            // BR-121: what is booked stays booked, for the application and for somebody with SQL. A mistake is corrected with a new entry.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION finance.entries_are_final() RETURNS trigger LANGUAGE plpgsql AS $fn$
                BEGIN
                    RAISE EXCEPTION '% is final: rows are never changed or deleted. Correct a mistake with a new row.', TG_TABLE_NAME USING ERRCODE = 'integrity_constraint_violation';
                END $fn$;
                CREATE TRIGGER "TR_WalletTransactions_Final" BEFORE UPDATE OR DELETE ON finance."WalletTransactions" FOR EACH ROW EXECUTE FUNCTION finance.entries_are_final();
                CREATE TRIGGER "TR_WalletTransactions_NoTruncate" BEFORE TRUNCATE ON finance."WalletTransactions" FOR EACH STATEMENT EXECUTE FUNCTION finance.entries_are_final();
                CREATE TRIGGER "TR_AdminLogs_Final" BEFORE UPDATE OR DELETE ON finance."AdminLogs" FOR EACH ROW EXECUTE FUNCTION finance.entries_are_final();
                CREATE TRIGGER "TR_AdminLogs_NoTruncate" BEFORE TRUNCATE ON finance."AdminLogs" FOR EACH STATEMENT EXECUTE FUNCTION finance.entries_are_final();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TR_WalletTransactions_Final" ON finance."WalletTransactions";
                DROP TRIGGER IF EXISTS "TR_WalletTransactions_NoTruncate" ON finance."WalletTransactions";
                DROP TRIGGER IF EXISTS "TR_AdminLogs_Final" ON finance."AdminLogs";
                DROP TRIGGER IF EXISTS "TR_AdminLogs_NoTruncate" ON finance."AdminLogs";
                DROP FUNCTION IF EXISTS finance.entries_are_final();
                """);

            migrationBuilder.DropTable(
                name: "AdminLogs",
                schema: "finance");

            migrationBuilder.DropTable(
                name: "MoneyDifferences",
                schema: "finance");

            migrationBuilder.DropTable(
                name: "WalletCorrections",
                schema: "finance");

            migrationBuilder.DropTable(
                name: "MoneyChecks",
                schema: "finance");

            migrationBuilder.DropIndex(
                name: "IX_WalletTransactions_OccurredAt",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropIndex(
                name: "UX_WalletTransactions_BookingKey",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Wallet.CorrectionSecondAdminFrom");

            migrationBuilder.DropColumn(
                name: "BookingKey",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered', 'goods_loss_paid')");
        }
    }
}

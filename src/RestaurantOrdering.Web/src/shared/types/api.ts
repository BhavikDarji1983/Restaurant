export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  correlationId?: string;
  errorCode?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  public readonly status: number;
  public readonly errorCode: string;
  public readonly correlationId?: string;
  public readonly fieldErrors?: Record<string, string[]>;

  constructor(
    message: string,
    status: number,
    errorCode = 'api_error',
    correlationId?: string,
    fieldErrors?: Record<string, string[]>,
  ) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.errorCode = errorCode;
    this.correlationId = correlationId;
    this.fieldErrors = fieldErrors;
  }
}

export interface SystemInfoDto {
  service: string;
  version: string;
  environment: string;
  utcTime: string;
}

export interface HealthCheckItem {
  name: string;
  status: string;
  durationMs: number;
}

export interface HealthReportDto {
  status: string;
  totalDurationMs: number;
  checks: HealthCheckItem[];
}

export interface AssignedBranchDto {
  branchId: string;
  restaurantId: string;
  name: string;
  code: string;
}

export interface CurrentUserDto {
  userId: string;
  email: string;
  fullName: string;
  tenantId: string | null;
  tenantName: string | null;
  roles: string[];
  assignedBranches: AssignedBranchDto[];
  phoneNumber?: string | null;
}

export interface UpdateProfileRequest {
  fullName: string;
  phoneNumber?: string | null;
}

export interface AuthResponseDto {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  user: CurrentUserDto;
}

export interface BranchSummaryDto {
  id: string;
  tenantId: string;
  restaurantId: string;
  name: string;
  code: string;
  timeZoneId: string;
  isActive: boolean;
}

export interface StaffMemberDto {
  userId: string;
  email: string;
  fullName: string;
  isActive: boolean;
  roles: string[];
  assignedBranchIds: string[];
}

export type TenantAssignableRole =
  | 'TenantOwner'
  | 'BranchManager'
  | 'Staff'
  | 'KitchenStaff';

export interface CreateStaffUserRequest {
  email: string;
  fullName: string;
  password: string;
  role: TenantAssignableRole;
  branchIds: string[];
}

export interface RestaurantDto {
  id: string;
  tenantId: string;
  name: string;
  slug: string;
  isActive: boolean;
}

export interface RestaurantSettingsDto {
  restaurantId: string;
  currencyCode: string;
  taxRatePercent: number;
  serviceChargePercent: number;
  allowGuestCancellationBeforeConfirm: boolean;
  qrSessionExpiryMinutes: number;
}

export interface PagedResultDto<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface DiningAreaDto {
  id: string;
  tenantId: string;
  branchId: string;
  name: string;
  sortOrder: number;
  isActive: boolean;
}

export interface RestaurantTableDto {
  id: string;
  tenantId: string;
  branchId: string;
  diningAreaId: string | null;
  diningAreaName: string | null;
  tableNumber: string;
  capacity: number;
  isActive: boolean;
  activeQrTokenCount: number;
}

export interface QrTokenSummaryDto {
  id: string;
  tableId: string;
  tokenHint: string;
  createdAtUtc: string;
  expiresAtUtc: string | null;
  revokedAtUtc: string | null;
  revokedReason: string | null;
  isActive: boolean;
}

export interface GeneratedQrTokenDto {
  token: QrTokenSummaryDto;
  rawToken: string;
  scanUrl: string;
  svgMarkup: string;
}

export interface QrResolveResponseDto {
  sessionToken: string;
  sessionExpiresAtUtc: string;
  restaurantName: string;
  branchName: string;
  tableNumber: string;
  currencyCode: string;
  taxRatePercent: number;
  serviceChargePercent: number;
  brandDisplayName?: string | null;
  logoUrl?: string | null;
  primaryColorHex?: string | null;
  qrDisplayMode?: QrDisplayMode;
}

export interface GuestSessionInfoDto {
  sessionId: string;
  expiresAtUtc: string;
  lastActivityAtUtc: string;
  restaurantName: string;
  branchName: string;
  tableNumber: string;
  currencyCode: string;
  taxRatePercent: number;
  serviceChargePercent: number;
  brandDisplayName?: string | null;
  logoUrl?: string | null;
  primaryColorHex?: string | null;
  qrDisplayMode?: QrDisplayMode;
}

export interface MenuCategoryDto {
  id: string;
  tenantId: string;
  restaurantId: string;
  name: string;
  description: string | null;
  sortOrder: number;
  isActive: boolean;
}

export interface MenuItemVariantDto {
  id: string;
  name: string;
  price: number;
  isDefault: boolean;
  sortOrder: number;
  isActive: boolean;
}

export interface MenuItemModifierDto {
  id: string;
  name: string;
  priceDelta: number;
  isDefault: boolean;
  sortOrder: number;
  isActive: boolean;
}

export interface MenuItemModifierGroupDto {
  id: string;
  name: string;
  isRequired: boolean;
  minSelections: number;
  maxSelections: number;
  sortOrder: number;
  isActive: boolean;
  modifiers: MenuItemModifierDto[];
}

export interface MenuItemSummaryDto {
  id: string;
  tenantId: string;
  restaurantId: string;
  menuCategoryId: string;
  categoryName: string;
  name: string;
  description: string | null;
  sku: string | null;
  basePrice: number;
  imageUrl: string | null;
  isVegetarian: boolean;
  isVegan: boolean;
  isGlutenFree: boolean;
  isSpicy: boolean;
  allergenInfo: string | null;
  sortOrder: number;
  isActive: boolean;
}

export interface MenuItemDetailDto extends MenuItemSummaryDto {
  variants: MenuItemVariantDto[];
  modifierGroups: MenuItemModifierGroupDto[];
}

export interface BranchMenuItemAvailabilityDto {
  menuItemId: string;
  itemName: string;
  categoryName: string;
  basePrice: number;
  isItemActive: boolean;
  isAvailable: boolean;
  dailyStockLimit: number | null;
  branchPriceOverride: number | null;
  unavailableReason: string | null;
}

export interface PublicMenuItemDto {
  id: string;
  categoryId: string;
  name: string;
  description: string | null;
  effectivePrice: number;
  imageUrl: string | null;
  isVegetarian: boolean;
  isVegan: boolean;
  isGlutenFree: boolean;
  isSpicy: boolean;
  allergenInfo: string | null;
  isAvailable: boolean;
  unavailableReason: string | null;
  variants: MenuItemVariantDto[];
  modifierGroups: MenuItemModifierGroupDto[];
}

export interface PublicMenuCategoryDto {
  id: string;
  name: string;
  description: string | null;
  items: PublicMenuItemDto[];
}

export interface PublicMenuResponseDto {
  restaurantName: string;
  branchName: string;
  tableNumber: string;
  currencyCode: string;
  taxRatePercent: number;
  serviceChargePercent: number;
  categories: PublicMenuCategoryDto[];
  brandDisplayName?: string | null;
  logoUrl?: string | null;
  primaryColorHex?: string | null;
  qrDisplayMode?: QrDisplayMode;
  brochure?: PublicBrochureDto | null;
}

export interface CartLineRequest {
  menuItemId: string;
  variantId: string | null;
  modifierIds: string[];
  quantity: number;
  specialInstructions?: string | null;
}

export interface ValidatedCartModifierDto {
  modifierId: string;
  name: string;
  priceDelta: number;
}

export interface ValidatedCartLineDto {
  lineIndex: number;
  menuItemId: string;
  itemName: string;
  variantId: string | null;
  variantName: string | null;
  unitBasePrice: number;
  modifiersUnitDelta: number;
  unitEffectivePrice: number;
  quantity: number;
  lineTotal: number;
  isAvailable: boolean;
  unavailableReason: string | null;
  specialInstructions: string | null;
  modifiers: ValidatedCartModifierDto[];
}

export interface ValidatedCartIssueDto {
  lineIndex: number;
  menuItemId: string;
  code: string;
  message: string;
}

export interface ValidatedCartResponseDto {
  currencyCode: string;
  taxRatePercent: number;
  serviceChargePercent: number;
  subtotal: number;
  serviceChargeAmount: number;
  taxAmount: number;
  totalAmount: number;
  isValid: boolean;
  lines: ValidatedCartLineDto[];
  issues: ValidatedCartIssueDto[];
}

export type OrderStatus =
  | 'Pending'
  | 'Confirmed'
  | 'Preparing'
  | 'Ready'
  | 'Served'
  | 'Completed'
  | 'Rejected'
  | 'Cancelled';

export type OrderPaymentStatus =
  | 'Unpaid'
  | 'Pending'
  | 'Paid'
  | 'PartiallyRefunded'
  | 'Refunded'
  | 'Failed';

export interface OrderSummaryDto {
  id: string;
  tenantId: string;
  branchId: string;
  orderNumber: string;
  tableNumber: string;
  status: OrderStatus;
  paymentStatus: OrderPaymentStatus;
  currencyCode: string;
  totalAmount: number;
  itemCount: number;
  placedAtUtc: string;
}

export interface OrderItemModifierDto {
  id: string;
  modifierId: string;
  modifierName: string;
  priceDelta: number;
}

export interface OrderItemDto {
  id: string;
  menuItemId: string;
  variantId: string | null;
  itemName: string;
  variantName: string | null;
  unitBasePrice: number;
  modifiersUnitDelta: number;
  unitEffectivePrice: number;
  quantity: number;
  lineTaxAmount: number;
  lineTotal: number;
  specialInstructions: string | null;
  modifiers: OrderItemModifierDto[];
}

export interface OrderStatusHistoryDto {
  id: string;
  fromStatus: OrderStatus | null;
  toStatus: OrderStatus;
  actorType: string;
  actorDisplayName: string | null;
  reason: string | null;
  changedAtUtc: string;
}

export interface OrderDetailDto {
  id: string;
  tenantId: string;
  restaurantId: string;
  branchId: string;
  tableId: string;
  orderNumber: string;
  tableNumber: string;
  status: OrderStatus;
  paymentStatus: OrderPaymentStatus;
  currencyCode: string;
  taxRatePercent: number;
  serviceChargePercent: number;
  subtotal: number;
  discountAmount: number;
  serviceChargeAmount: number;
  taxAmount: number;
  totalAmount: number;
  customerNotes: string | null;
  placedAtUtc: string;
  confirmedAtUtc: string | null;
  completedAtUtc: string | null;
  cancelledAtUtc: string | null;
  items: OrderItemDto[];
  statusHistory: OrderStatusHistoryDto[];
}

export type PaymentMethod = 'Cash' | 'OnlineRazorpay' | 'ManualCounter';
export type PaymentProviderType = 'Cash' | 'Manual' | 'Razorpay';
export type PaymentState =
  | 'Pending'
  | 'Authorized'
  | 'Captured'
  | 'PartiallyRefunded'
  | 'Refunded'
  | 'Failed'
  | 'Cancelled';
export type PaymentTransactionType =
  | 'CreateOrder'
  | 'Authorization'
  | 'Capture'
  | 'WebhookEvent'
  | 'Refund'
  | 'CashRecorded'
  | 'Failure';
export type RefundStatus = 'Pending' | 'Processed' | 'Failed';

export interface PaymentCheckoutPayloadDto {
  provider: string;
  providerOrderId: string | null;
  keyId: string | null;
  amountSubunits: number;
  currencyCode: string;
  orderNumber: string;
  description: string;
}

export interface PaymentTransactionDto {
  id: string;
  provider: PaymentProviderType;
  type: PaymentTransactionType;
  providerEventId: string | null;
  providerReferenceId: string | null;
  amount: number;
  currencyCode: string;
  status: string;
  occurredAtUtc: string;
}

export interface RefundDto {
  id: string;
  provider: PaymentProviderType;
  providerRefundId: string | null;
  amount: number;
  currencyCode: string;
  status: RefundStatus;
  reason: string;
  failureReason: string | null;
  requestedByDisplayName: string | null;
  createdAtUtc: string;
  processedAtUtc: string | null;
}

export interface PaymentDto {
  id: string;
  orderId: string;
  orderNumber: string;
  method: PaymentMethod;
  provider: PaymentProviderType;
  status: PaymentState;
  currencyCode: string;
  amount: number;
  refundedAmount: number;
  providerOrderId: string | null;
  providerPaymentId: string | null;
  failureCode: string | null;
  failureReason: string | null;
  notes: string | null;
  recordedByDisplayName: string | null;
  createdAtUtc: string;
  paidAtUtc: string | null;
  checkout: PaymentCheckoutPayloadDto | null;
  transactions: PaymentTransactionDto[];
  refunds: RefundDto[];
}

export interface RestaurantDto {
  id: string;
  tenantId: string;
  name: string;
  slug: string;
  isActive: boolean;
}

export interface RestaurantSettingsDto {
  restaurantId: string;
  currencyCode: string;
  taxRatePercent: number;
  serviceChargePercent: number;
  allowGuestCancellationBeforeConfirm: boolean;
  qrSessionExpiryMinutes: number;
}

export interface BranchOperatingHoursDto {
  day: string | number;
  isClosed: boolean;
  openTime: string;
  closeTime: string;
}

export interface TenantBrandingDto {
  tenantId: string;
  tenantName: string;
  slug: string;
  brandDisplayName: string | null;
  primaryColorHex: string | null;
  logoUrl: string | null;
  supportEmail: string | null;
  supportPhone: string | null;
}

export interface DailyRevenueSummary {
  date: string;
  orderCount: number;
  grossRevenue: number;
  serviceChargeAmount: number;
  taxAmount: number;
  collectedAmount: number;
  refundedAmount: number;
  netCollectedAmount: number;
}

export interface BranchRevenueSummary {
  branchId: string;
  branchName: string;
  branchCode: string;
  orderCount: number;
  grossRevenue: number;
  collectedTotal: number;
  refundedTotal: number;
  netCollected: number;
}

export interface TopItemMetric {
  menuItemId: string;
  itemName: string;
  quantitySold: number;
  itemRevenue: number;
}

export interface OrderRevenueReportDto {
  tenantId: string;
  branchId: string | null;
  timeZoneId: string;
  fromUtc: string;
  toUtc: string;
  currencyCode: string;
  totalOrders: number;
  activeOrders: number;
  completedOrders: number;
  cancelledOrRejectedOrders: number;
  grossSalesSubtotal: number;
  serviceChargeTotal: number;
  taxTotal: number;
  grossOrderTotal: number;
  averageOrderValue: number;
  cashCollectedTotal: number;
  onlineCollectedTotal: number;
  totalCollected: number;
  totalRefunded: number;
  netCollectedRevenue: number;
  outstandingUnpaidTotal: number;
  dailyBreakdown: DailyRevenueSummary[];
  branchBreakdown: BranchRevenueSummary[];
  topItems: TopItemMetric[];
}

export type QrDisplayMode = 'DigitalMenu' | 'Brochure';

export interface MenuImportRowDto {
  rowNumber: number;
  categoryName: string;
  itemName: string;
  description: string | null;
  price: number | null;
  sku: string | null;
  isVegetarian: boolean;
  isVegan: boolean;
  isGlutenFree: boolean;
  isSpicy: boolean;
  allergenInfo: string | null;
  isAvailable: boolean;
  validationErrors: string[];
  isDuplicate: boolean;
}

export interface MenuImportPreviewResponseDto {
  fileName: string;
  sourceType: string;
  extractorUsed: string;
  requiresManualReview: boolean;
  warnings: string[];
  rows: MenuImportRowDto[];
}

export interface ConfirmMenuImportItemRequest {
  categoryName: string;
  itemName: string;
  price: number;
  description: string | null;
  sku: string | null;
  isVegetarian: boolean;
  isVegan: boolean;
  isGlutenFree: boolean;
  isSpicy: boolean;
  allergenInfo: string | null;
  isAvailable: boolean;
}

export interface ConfirmMenuImportRequest {
  items: ConfirmMenuImportItemRequest[];
  duplicateStrategy: 'skip' | 'update' | 'create';
  autoCreateCategories: boolean;
}

export interface ConfirmMenuImportResultDto {
  categoriesCreated: number;
  itemsCreated: number;
  itemsUpdated: number;
  itemsSkipped: number;
  warnings: string[];
}

export interface BrochureSectionItemDto {
  menuItemId: string | null;
  name: string;
  description: string | null;
  price: number;
  imageUrl: string | null;
  isVegetarian: boolean;
  isVegan: boolean;
  isGlutenFree: boolean;
  isSpicy: boolean;
  allergenInfo: string | null;
  isAvailable: boolean;
}

export interface BrochureSectionDto {
  id: string;
  title: string;
  subtitle: string | null;
  menuCategoryId: string | null;
  sortOrder: number;
  items: BrochureSectionItemDto[];
}

export type BrochureThemeKey = 'classic' | 'bistro' | 'minimal' | 'dark';
export type BrochureLayoutStyle = 'single-column' | 'two-column' | 'cards';

export interface MenuBrochureDto {
  restaurantId: string;
  title: string;
  subtitle: string | null;
  footerText: string | null;
  themeKey: BrochureThemeKey;
  primaryColorHex: string | null;
  accentColorHex: string | null;
  layoutStyle: BrochureLayoutStyle;
  showLogo: boolean;
  showPrices: boolean;
  showDescriptions: boolean;
  showDietaryBadges: boolean;
  showItemImages: boolean;
  useUploadedAsset: boolean;
  uploadedAssetUrl: string | null;
  uploadedAssetContentType: string | null;
  uploadedAssetFileName: string | null;
  sections: BrochureSectionDto[];
  isPublished: boolean;
  publishedAtUtc: string | null;
  qrDisplayMode: QrDisplayMode;
  updatedAtUtc: string;
}

export interface PublicBrochureDto {
  title: string;
  subtitle: string | null;
  footerText: string | null;
  themeKey: BrochureThemeKey;
  primaryColorHex: string | null;
  accentColorHex: string | null;
  layoutStyle: BrochureLayoutStyle;
  showLogo: boolean;
  showPrices: boolean;
  showDescriptions: boolean;
  showDietaryBadges: boolean;
  showItemImages: boolean;
  useUploadedAsset: boolean;
  uploadedAssetUrl: string | null;
  uploadedAssetContentType: string | null;
  uploadedAssetFileName: string | null;
  currencyCode: string;
  brandDisplayName: string | null;
  logoUrl: string | null;
  restaurantName: string;
  branchName: string;
  tableNumber: string;
  sections: BrochureSectionDto[];
  publishedAtUtc: string | null;
}

export interface SaveMenuBrochureRequest {
  title: string;
  subtitle: string | null;
  footerText: string | null;
  themeKey: BrochureThemeKey;
  primaryColorHex: string | null;
  accentColorHex: string | null;
  layoutStyle: BrochureLayoutStyle;
  showLogo: boolean;
  showPrices: boolean;
  showDescriptions: boolean;
  showDietaryBadges: boolean;
  showItemImages: boolean;
  useUploadedAsset: boolean;
  sections: BrochureSectionDto[];
}

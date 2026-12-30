-- Hotel booking database (MySQL 8.0+)
-- Reference only: the real tables are created by EF Core migrations.
-- To try it, run this file on a NEW, EMPTY database.
-- Money is DECIMAL(18,0) in VND. Times are stored in UTC.

SET NAMES utf8mb4;

-- ============================================================
-- 1. Accounts and roles
-- ============================================================

-- Login accounts (customers and staff). Created by ASP.NET Core Identity.
CREATE TABLE AspNetUsers (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  FullName VARCHAR(150) NOT NULL,
  LockReason VARCHAR(500) NULL,
  UserName VARCHAR(256) NULL,
  NormalizedUserName VARCHAR(256) NULL,
  Email VARCHAR(256) NULL,
  NormalizedEmail VARCHAR(256) NULL,
  EmailConfirmed BOOLEAN NOT NULL,
  PasswordHash LONGTEXT NULL,                              -- NULL when the user only signs in with Google
  SecurityStamp LONGTEXT NULL,
  ConcurrencyStamp LONGTEXT NULL,
  PhoneNumber LONGTEXT NULL,
  PhoneNumberConfirmed BOOLEAN NOT NULL,
  TwoFactorEnabled BOOLEAN NOT NULL,
  LockoutEnd DATETIME NULL,
  LockoutEnabled BOOLEAN NOT NULL,
  AccessFailedCount INT NOT NULL,
  UNIQUE KEY UserNameIndex (NormalizedUserName),
  INDEX EmailIndex (NormalizedEmail)
);

-- Customer, Receptionist, Housekeeper, Manager, Admin.
CREATE TABLE AspNetRoles (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  Name VARCHAR(256) NULL,
  NormalizedName VARCHAR(256) NULL,
  ConcurrencyStamp LONGTEXT NULL,
  UNIQUE KEY RoleNameIndex (NormalizedName)
);

INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp) VALUES
  (1, 'Customer', 'CUSTOMER', 'Customer'),
  (2, 'Receptionist', 'RECEPTIONIST', 'Receptionist'),
  (3, 'Housekeeper', 'HOUSEKEEPER', 'Housekeeper'),
  (4, 'Manager', 'MANAGER', 'Manager'),
  (5, 'Admin', 'ADMIN', 'Admin');

-- Which user has which role.
CREATE TABLE AspNetUserRoles (
  UserId BIGINT NOT NULL,
  RoleId BIGINT NOT NULL,
  PRIMARY KEY (UserId, RoleId),
  FOREIGN KEY (UserId) REFERENCES AspNetUsers(Id) ON DELETE CASCADE,
  FOREIGN KEY (RoleId) REFERENCES AspNetRoles(Id) ON DELETE CASCADE
);

-- Which role has which permission.
CREATE TABLE AspNetRoleClaims (
  Id INT AUTO_INCREMENT PRIMARY KEY,
  RoleId BIGINT NOT NULL,
  ClaimType LONGTEXT NULL,
  ClaimValue LONGTEXT NULL,
  FOREIGN KEY (RoleId) REFERENCES AspNetRoles(Id) ON DELETE CASCADE
);

-- Created by Identity, not used in this project.
CREATE TABLE AspNetUserClaims (
  Id INT AUTO_INCREMENT PRIMARY KEY,
  UserId BIGINT NOT NULL,
  ClaimType LONGTEXT NULL,
  ClaimValue LONGTEXT NULL,
  FOREIGN KEY (UserId) REFERENCES AspNetUsers(Id) ON DELETE CASCADE
);

-- Google login.
CREATE TABLE AspNetUserLogins (
  LoginProvider VARCHAR(128) NOT NULL,
  ProviderKey VARCHAR(128) NOT NULL,
  ProviderDisplayName LONGTEXT NULL,
  UserId BIGINT NOT NULL,
  PRIMARY KEY (LoginProvider, ProviderKey),
  FOREIGN KEY (UserId) REFERENCES AspNetUsers(Id) ON DELETE CASCADE
);

-- Created by Identity, not used in this project.
CREATE TABLE AspNetUserTokens (
  UserId BIGINT NOT NULL,
  LoginProvider VARCHAR(128) NOT NULL,
  Name VARCHAR(128) NOT NULL,
  Value LONGTEXT NULL,
  PRIMARY KEY (UserId, LoginProvider, Name),
  FOREIGN KEY (UserId) REFERENCES AspNetUsers(Id) ON DELETE CASCADE
);

-- Lets a user stay signed in after the access token expires.
CREATE TABLE RefreshToken (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  UserId BIGINT NOT NULL,
  SessionId CHAR(36) NOT NULL,                             -- same value for all tokens of one login
  TokenHash CHAR(64) NOT NULL UNIQUE,                      -- hash only, never the real token
  ExpiresAt DATETIME(6) NOT NULL,
  RevokedAt DATETIME(6) NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  INDEX (UserId, SessionId),
  FOREIGN KEY (UserId) REFERENCES AspNetUsers(Id)
);

-- ============================================================
-- 2. Guests
-- ============================================================

-- A person who books. May have no account (phone and walk-in guests).
CREATE TABLE Guest (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  UserId BIGINT NULL UNIQUE,                               -- NULL: guest has no account
  FullName VARCHAR(150) NOT NULL,
  PhoneNumber VARCHAR(20) NULL,
  Email VARCHAR(256) NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  INDEX (PhoneNumber),
  INDEX (Email),
  FOREIGN KEY (UserId) REFERENCES AspNetUsers(Id)
);

-- Company information for invoices.
CREATE TABLE Company (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  GuestId BIGINT NOT NULL,
  Name VARCHAR(250) NOT NULL,
  TaxCode VARCHAR(20) NOT NULL,
  Address VARCHAR(500) NOT NULL,
  InvoiceEmail VARCHAR(256) NULL,
  FOREIGN KEY (GuestId) REFERENCES Guest(Id)
);

-- ============================================================
-- 3. Rooms
-- ============================================================

-- What guests book: Standard, Deluxe, Suite...
CREATE TABLE RoomTier (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  Name VARCHAR(100) NOT NULL UNIQUE,
  Description LONGTEXT NULL,
  Area DECIMAL(6,1) NOT NULL,
  Capacity INT NOT NULL,                                   -- maximum number of people
  BedType VARCHAR(100) NOT NULL,
  BasePrice DECIMAL(18,0) NOT NULL,
  WeekendPrice DECIMAL(18,0) NOT NULL,
  IsActive BOOLEAN NOT NULL,                               -- TRUE: on sale
  CHECK (BasePrice > 0 AND WeekendPrice > 0 AND Capacity > 0)
);

CREATE TABLE RoomTierImage (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  RoomTierId BIGINT NOT NULL,
  Url VARCHAR(500) NOT NULL,
  SortOrder INT NOT NULL DEFAULT 0,
  FOREIGN KEY (RoomTierId) REFERENCES RoomTier(Id)
);

CREATE TABLE Amenity (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  Name VARCHAR(100) NOT NULL UNIQUE
);

CREATE TABLE RoomTierAmenity (
  RoomTierId BIGINT NOT NULL,
  AmenityId BIGINT NOT NULL,
  PRIMARY KEY (RoomTierId, AmenityId),
  FOREIGN KEY (RoomTierId) REFERENCES RoomTier(Id),
  FOREIGN KEY (AmenityId) REFERENCES Amenity(Id)
);

-- A physical room: 301, 302...
CREATE TABLE Room (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  RoomTierId BIGINT NOT NULL,
  RoomNumber VARCHAR(10) NOT NULL UNIQUE,
  Floor INT NOT NULL,
  CleaningStatus ENUM('Dirty','Cleaning','Clean') NOT NULL DEFAULT 'Clean',
  IsCleaningPriority BOOLEAN NOT NULL DEFAULT FALSE,       -- a guest is waiting for this room
  IsActive BOOLEAN NOT NULL DEFAULT TRUE,
  FOREIGN KEY (RoomTierId) REFERENCES RoomTier(Id)
);

-- Broken items reported by staff.
CREATE TABLE Incident (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  RoomId BIGINT NOT NULL,
  ReportedById BIGINT NOT NULL,
  Description VARCHAR(1000) NOT NULL,
  ImageUrl VARCHAR(500) NULL,
  Status ENUM('New','InProgress','Resolved') NOT NULL DEFAULT 'New',
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  FOREIGN KEY (RoomId) REFERENCES Room(Id),
  FOREIGN KEY (ReportedById) REFERENCES AspNetUsers(Id)
);

-- Dates when a room cannot be sold. EndDate is not included.
CREATE TABLE Maintenance (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  RoomId BIGINT NOT NULL,
  StartDate DATE NOT NULL,
  EndDate DATE NOT NULL,
  Reason VARCHAR(500) NOT NULL,
  CreatedById BIGINT NOT NULL,
  IncidentId BIGINT NULL,
  LiftedAt DATETIME(6) NULL,                               -- set when maintenance ends early
  CHECK (EndDate > StartDate),
  INDEX (RoomId, StartDate, EndDate),
  FOREIGN KEY (RoomId) REFERENCES Room(Id),
  FOREIGN KEY (CreatedById) REFERENCES AspNetUsers(Id),
  FOREIGN KEY (IncidentId) REFERENCES Incident(Id)
);

-- ============================================================
-- 4. Prices and policies
-- ============================================================

-- Special price for a date range. EndDate is not included.
CREATE TABLE SeasonalPrice (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  RoomTierId BIGINT NOT NULL,
  Name VARCHAR(100) NOT NULL,
  StartDate DATE NOT NULL,
  EndDate DATE NOT NULL,
  Price DECIMAL(18,0) NOT NULL,
  CHECK (EndDate > StartDate AND Price > 0),
  INDEX (RoomTierId, StartDate, EndDate),
  FOREIGN KEY (RoomTierId) REFERENCES RoomTier(Id)
);

CREATE TABLE Voucher (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  Code VARCHAR(30) NOT NULL UNIQUE,
  Type ENUM('Percent','FixedAmount') NOT NULL,
  Value DECIMAL(18,0) NOT NULL,
  MaxDiscount DECIMAL(18,0) NULL,
  ValidFrom DATETIME(6) NOT NULL,
  ValidTo DATETIME(6) NOT NULL,
  UsageLimit INT NOT NULL,
  UsedCount INT NOT NULL DEFAULT 0,
  IsCompanyOnly BOOLEAN NOT NULL DEFAULT FALSE,
  CHECK (UsedCount >= 0 AND UsedCount <= UsageLimit)
);

-- Hotel rules. Every change adds a new row, old bookings keep the old row.
CREATE TABLE HotelPolicy (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  ValidFrom DATETIME(6) NOT NULL,
  CheckInTime TIME NOT NULL,
  CheckOutTime TIME NOT NULL,
  DepositPercent INT NOT NULL,
  FreeCancelHours INT NOT NULL,
  HoldMinutes INT NOT NULL,
  DepositLinkMinutes INT NOT NULL,
  CheckOutReminderMinutes INT NOT NULL,
  DoorCheckDelayMinutes INT NOT NULL,
  UnpaidHoldUntil TIME NOT NULL,
  PaidHoldUntil TIME NOT NULL,
  LateCheckOutFees JSON NOT NULL,                          -- [{"until":"15:00","percent":30},{"until":"18:00","percent":50}]
  TaxRate DECIMAL(5,2) NOT NULL,
  CreatedById BIGINT NULL,
  FOREIGN KEY (CreatedById) REFERENCES AspNetUsers(Id),
  CHECK (DepositPercent BETWEEN 1 AND 100)
);

-- ============================================================
-- 5. Bookings
-- ============================================================

-- Prevents overbooking: one row per room tier per night.
CREATE TABLE RoomInventory (
  RoomTierId BIGINT NOT NULL,
  StayDate DATE NOT NULL,
  TotalRooms INT NOT NULL,                                 -- rooms that can be sold that night
  HeldRooms INT NOT NULL DEFAULT 0,                        -- rooms already held or booked
  PRIMARY KEY (RoomTierId, StayDate),
  CHECK (HeldRooms >= 0 AND TotalRooms >= 0),
  FOREIGN KEY (RoomTierId) REFERENCES RoomTier(Id)
);

-- One reservation. May contain several rooms.
CREATE TABLE Booking (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingCode VARCHAR(20) NOT NULL UNIQUE,
  GuestId BIGINT NOT NULL,
  Source ENUM('Web','FrontDesk','Phone') NOT NULL,
  Status ENUM('PendingPayment','Confirmed','CheckedIn','AwaitingSettlement','CheckedOut','Expired','Cancelled','NoShow') NOT NULL,
  PaymentOption ENUM('Full','Deposit','PayAtHotel') NOT NULL,
  CheckInDate DATE NOT NULL,
  CheckOutDate DATE NOT NULL,                              -- latest check-out date of all rooms
  GuestCount INT NOT NULL,
  ExpectedArrival VARCHAR(10) NULL,
  HoldExpiresAt DATETIME(6) NULL,                          -- PendingPayment expires at this time
  ArrivalDeadline DATETIME(6) NULL,                        -- after this time the booking becomes NoShow
  FreeCancelUntil DATETIME(6) NULL,
  CheckInCode VARCHAR(12) NULL UNIQUE,
  DepositLinkHash CHAR(64) NULL UNIQUE,
  RoomAmount DECIMAL(18,0) NOT NULL,
  DiscountAmount DECIMAL(18,0) NOT NULL DEFAULT 0,
  CancelFee DECIMAL(18,0) NOT NULL DEFAULT 0,
  VoucherId BIGINT NULL,
  HotelPolicyId BIGINT NOT NULL,
  CreatedById BIGINT NULL,                                 -- NULL when the customer booked online
  SpecialRequest VARCHAR(500) NULL,
  CompanyId BIGINT NULL,
  ConfirmedAt DATETIME(6) NULL,
  SeenAt DATETIME(6) NULL,                                 -- NULL: receptionist has not seen it yet
  CancelledAt DATETIME(6) NULL,
  CancelReason VARCHAR(500) NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  Version INT NOT NULL DEFAULT 1,                          -- EF Core concurrency token
  PendingGuestId BIGINT GENERATED ALWAYS AS (IF(Status = 'PendingPayment' AND Source = 'Web', GuestId, NULL)) VIRTUAL,
  UNIQUE KEY UQ_Booking_PendingGuestId (PendingGuestId),   -- one unpaid web booking per guest
  CHECK (CheckOutDate > CheckInDate AND DiscountAmount <= RoomAmount AND GuestCount > 0),
  INDEX (Status, HoldExpiresAt),
  INDEX (Status, CheckInDate),
  INDEX (GuestId, CreatedAt),
  FOREIGN KEY (GuestId) REFERENCES Guest(Id),
  FOREIGN KEY (VoucherId) REFERENCES Voucher(Id),
  FOREIGN KEY (HotelPolicyId) REFERENCES HotelPolicy(Id),
  FOREIGN KEY (CreatedById) REFERENCES AspNetUsers(Id),
  FOREIGN KEY (CompanyId) REFERENCES Company(Id)
);

-- One row per room in the booking.
CREATE TABLE BookingRoom (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingId BIGINT NOT NULL,
  RoomTierId BIGINT NOT NULL,                              -- the tier the guest booked, never changes
  CheckOutDate DATE NOT NULL,
  LateCheckOutAt DATETIME(6) NULL,                         -- set when late check-out is accepted
  FOREIGN KEY (BookingId) REFERENCES Booking(Id),
  FOREIGN KEY (RoomTierId) REFERENCES RoomTier(Id)
);

-- Price of each night, saved at booking time.
CREATE TABLE BookingNight (
  BookingRoomId BIGINT NOT NULL,
  StayDate DATE NOT NULL,
  RoomTierId BIGINT NOT NULL,                              -- the tier that is occupied that night, changes on a free upgrade
  Price DECIMAL(18,0) NOT NULL,
  IsHeld BOOLEAN NOT NULL DEFAULT TRUE,                    -- FALSE: the night was given back to RoomInventory
  PRIMARY KEY (BookingRoomId, StayDate),
  FOREIGN KEY (BookingRoomId) REFERENCES BookingRoom(Id),
  FOREIGN KEY (RoomTierId) REFERENCES RoomTier(Id)
);

-- One review per booking.
CREATE TABLE Review (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingId BIGINT NOT NULL UNIQUE,
  Rating INT NOT NULL,
  Comment VARCHAR(1000) NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  CHECK (Rating BETWEEN 1 AND 5),
  FOREIGN KEY (BookingId) REFERENCES Booking(Id)
);

-- ============================================================
-- 6. Stay
-- ============================================================

-- Which physical room a guest stays in, including room changes.
CREATE TABLE RoomAssignment (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingRoomId BIGINT NOT NULL,
  RoomId BIGINT NOT NULL,
  StartedAt DATETIME(6) NOT NULL,
  EndedAt DATETIME(6) NULL,                                -- NULL: guest is still in the room
  Reason VARCHAR(500) NULL,
  StaffId BIGINT NOT NULL,
  OccupiedRoomId BIGINT GENERATED ALWAYS AS (IF(EndedAt IS NULL, RoomId, NULL)) VIRTUAL,
  UNIQUE KEY UQ_RoomAssignment_OccupiedRoomId (OccupiedRoomId), -- one room, one stay at a time
  FOREIGN KEY (BookingRoomId) REFERENCES BookingRoom(Id),
  FOREIGN KEY (RoomId) REFERENCES Room(Id),
  FOREIGN KEY (StaffId) REFERENCES AspNetUsers(Id)
);

-- People who actually stay, for residence declaration.
CREATE TABLE Occupant (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingRoomId BIGINT NOT NULL,
  FullName VARCHAR(150) NOT NULL,
  DateOfBirth DATE NULL,
  IdType ENUM('NationalId','Passport','Other') NOT NULL,
  IdNumberEncrypted VARBINARY(512) NOT NULL,               -- encrypted by the backend
  IdLastFour VARCHAR(4) NOT NULL,
  Nationality VARCHAR(60) NOT NULL,
  FOREIGN KEY (BookingRoomId) REFERENCES BookingRoom(Id)
);

-- Minibar, laundry, damage, late check-out...
CREATE TABLE Surcharge (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingRoomId BIGINT NOT NULL,
  Type ENUM('Minibar','Laundry','Damage','LateCheckOut','Other') NOT NULL,
  Amount DECIMAL(18,0) NOT NULL,
  Note VARCHAR(500) NULL,
  StaffId BIGINT NOT NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  CancelledAt DATETIME(6) NULL,                            -- wrong entries are cancelled, not deleted
  CHECK (Amount > 0),
  FOREIGN KEY (BookingRoomId) REFERENCES BookingRoom(Id),
  FOREIGN KEY (StaffId) REFERENCES AspNetUsers(Id)
);

-- Request to stay more nights.
CREATE TABLE StayExtension (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingRoomId BIGINT NOT NULL,
  RoomTierId BIGINT NOT NULL,
  OldCheckOutDate DATE NOT NULL,
  NewCheckOutDate DATE NOT NULL,
  Amount DECIMAL(18,0) NOT NULL,
  NightlyPrices JSON NOT NULL,                             -- price of each extra night
  Status ENUM('PendingPayment','Succeeded','Expired') NOT NULL,
  StaffId BIGINT NULL,                                     -- NULL when the customer extended online
  HoldExpiresAt DATETIME(6) NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PendingBookingRoomId BIGINT GENERATED ALWAYS AS (IF(Status = 'PendingPayment', BookingRoomId, NULL)) VIRTUAL,
  UNIQUE KEY UQ_StayExtension_PendingBookingRoomId (PendingBookingRoomId), -- one unpaid extension per room
  CHECK (NewCheckOutDate > OldCheckOutDate),
  INDEX (Status, HoldExpiresAt),
  FOREIGN KEY (BookingRoomId) REFERENCES BookingRoom(Id),
  FOREIGN KEY (RoomTierId) REFERENCES RoomTier(Id),
  FOREIGN KEY (StaffId) REFERENCES AspNetUsers(Id)
);

-- Staff knocked on the door after check-out time.
CREATE TABLE DoorCheck (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingRoomId BIGINT NOT NULL,
  StaffId BIGINT NOT NULL,
  CheckedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  Result ENUM('Left','LateCheckOut','Extension','NoAnswer') NOT NULL,
  FOREIGN KEY (BookingRoomId) REFERENCES BookingRoom(Id),
  FOREIGN KEY (StaffId) REFERENCES AspNetUsers(Id)
);

-- Housekeeping reports minibar or damage, receptionist turns it into a surcharge.
CREATE TABLE HousekeepingReport (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  RoomAssignmentId BIGINT NOT NULL,
  ReportedById BIGINT NOT NULL,
  Type ENUM('Minibar','Damage') NOT NULL,
  Description VARCHAR(500) NOT NULL,
  Status ENUM('Pending','Approved','Rejected') NOT NULL DEFAULT 'Pending',
  SurchargeId BIGINT NULL UNIQUE,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  FOREIGN KEY (RoomAssignmentId) REFERENCES RoomAssignment(Id),
  FOREIGN KEY (ReportedById) REFERENCES AspNetUsers(Id),
  FOREIGN KEY (SurchargeId) REFERENCES Surcharge(Id)
);

-- ============================================================
-- 7. Money
-- ============================================================

-- Every payment attempt is one row.
CREATE TABLE Payment (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  PaymentCode VARCHAR(40) NOT NULL UNIQUE,                 -- code sent to the payment gateway
  BookingId BIGINT NOT NULL,
  StayExtensionId BIGINT NULL,
  Method ENUM('VNPAY','Cash','Card','BankTransfer') NOT NULL,
  Purpose ENUM('Full','Deposit','Balance','Extension') NOT NULL,
  IdempotencyKey VARCHAR(64) NULL UNIQUE,                  -- clicking twice creates only one payment
  Amount DECIMAL(18,0) NOT NULL,
  Status ENUM('Created','Succeeded','Failed','AmountMismatch') NOT NULL,
  GatewayTransactionId VARCHAR(50) NULL UNIQUE,            -- save NULL when the gateway returns 0
  ReferenceCode VARCHAR(50) NULL,
  GatewayData JSON NULL,
  ReceivedById BIGINT NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  ProcessedAt DATETIME(6) NULL,
  CHECK (Amount > 0),
  INDEX (Status, ProcessedAt),
  FOREIGN KEY (BookingId) REFERENCES Booking(Id),
  FOREIGN KEY (StayExtensionId) REFERENCES StayExtension(Id),
  FOREIGN KEY (ReceivedById) REFERENCES AspNetUsers(Id)
);

-- Must be approved by a manager.
CREATE TABLE Refund (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  BookingId BIGINT NOT NULL,
  PaymentId BIGINT NOT NULL,
  Amount DECIMAL(18,0) NOT NULL,
  Reason VARCHAR(500) NOT NULL,
  Status ENUM('Pending','Approved','Succeeded','Rejected','Failed') NOT NULL DEFAULT 'Pending',
  Method ENUM('Gateway','Cash','BankTransfer') NULL,
  RequestCode VARCHAR(40) NULL UNIQUE,                     -- saved before calling the gateway, never send twice
  ReviewedById BIGINT NULL,
  ReviewedAt DATETIME(6) NULL,
  RejectReason VARCHAR(500) NULL,
  GatewayRefundId VARCHAR(50) NULL,
  RefundedAt DATETIME(6) NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  CHECK (Amount > 0),
  FOREIGN KEY (BookingId) REFERENCES Booking(Id),
  FOREIGN KEY (PaymentId) REFERENCES Payment(Id),
  FOREIGN KEY (ReviewedById) REFERENCES AspNetUsers(Id)
);

-- Receipts and demo invoices.
CREATE TABLE Document (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  DocumentNumber VARCHAR(30) NOT NULL UNIQUE,
  BookingId BIGINT NOT NULL,
  Type ENUM('Receipt','DemoInvoice') NOT NULL,
  Content JSON NOT NULL,                                   -- numbers copied at issue time
  IssuedById BIGINT NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  FOREIGN KEY (BookingId) REFERENCES Booking(Id),
  FOREIGN KEY (IssuedById) REFERENCES AspNetUsers(Id)
);

-- ============================================================
-- 8. System
-- ============================================================

CREATE TABLE Setting (
  SettingKey VARCHAR(100) PRIMARY KEY,
  Value TEXT NOT NULL
);

CREATE TABLE EmailTemplate (
  Code VARCHAR(50) PRIMARY KEY,
  Subject VARCHAR(250) NOT NULL,
  Content TEXT NOT NULL
);

-- Emails waiting to be sent, so failed emails can be retried.
CREATE TABLE EmailQueue (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  DedupKey VARCHAR(100) NOT NULL UNIQUE,                   -- for example checkout-reminder:123:2027-01-10
  BookingId BIGINT NULL,
  ToEmail VARCHAR(256) NOT NULL,
  TemplateCode VARCHAR(50) NOT NULL,
  Data JSON NOT NULL,
  Status ENUM('Pending','Sent','Failed') NOT NULL DEFAULT 'Pending',
  RetryCount INT NOT NULL DEFAULT 0,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  SentAt DATETIME(6) NULL,
  LastError VARCHAR(500) NULL,
  INDEX (Status, RetryCount),
  FOREIGN KEY (BookingId) REFERENCES Booking(Id),
  FOREIGN KEY (TemplateCode) REFERENCES EmailTemplate(Code)
);

-- Encryption keys of ASP.NET Core.
CREATE TABLE DataProtectionKeys (
  Id INT AUTO_INCREMENT PRIMARY KEY,
  FriendlyName TEXT NULL,
  Xml TEXT NULL
);

-- Who did what and when. Insert only. No foreign keys on purpose.
CREATE TABLE AuditLog (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  UserId BIGINT NULL,
  UserName VARCHAR(256) NOT NULL,                          -- system or vnpay when it is not a person
  Role VARCHAR(100) NULL,
  Category ENUM('Security','Booking','Payment','Pricing','Room','Setting') NOT NULL,
  Action VARCHAR(100) NOT NULL,
  EntityName VARCHAR(50) NULL,
  EntityId VARCHAR(50) NULL,
  BookingCode VARCHAR(20) NULL,
  Result ENUM('Succeeded','Failed','Blocked') NOT NULL,
  Reason VARCHAR(500) NULL,
  OldValues JSON NULL,
  NewValues JSON NULL,
  IpAddress VARCHAR(45) NULL,
  UserAgent VARCHAR(300) NULL,
  RequestId VARCHAR(64) NOT NULL,                          -- same value for all rows of one request
  INDEX (CreatedAt),
  INDEX (UserId, CreatedAt),
  INDEX (Category, CreatedAt),
  INDEX (BookingCode, CreatedAt),
  INDEX (EntityName, EntityId, CreatedAt)
);

-- Hash chain to detect changes in AuditLog (optional).
CREATE TABLE AuditLogSeal (
  Id BIGINT AUTO_INCREMENT PRIMARY KEY,
  FromId BIGINT NOT NULL,
  ToId BIGINT NOT NULL,
  RowTotal INT NOT NULL,
  PreviousHash CHAR(64) NOT NULL,
  Hash CHAR(64) NOT NULL,
  CreatedAt DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6)
);

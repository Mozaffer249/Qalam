# Packages and discounts

Admins and SuperAdmins can create a package in **Packages**, enter its names and descriptions in Arabic and English, set its original SAR price, and add one fixed course for each subject. The courses may span education domains. A teacher can enable package eligibility from the course form. Courses must be active, published, eligible, and matched to the exact subject. Turn on **Allow group courses** to include a fixed group course.

The offer stays hidden until activated and the sale window opens. Edit, deactivate, or delete an offer from the same dashboard. The student catalog hides an offer whenever an assigned course becomes unavailable. Edits apply to new quotes. Existing checkouts retain their original offer through their payment deadline, subject to course availability at settlement.

## Student checkout

1. Open Packages from Discover or a related course. Choose the primary learner and a time for every session in the package.
2. For group courses, the same roster applies across the package. The payer can include learners they own up to the smallest group capacity. The primary learner attends every assigned course.
3. Review the original amount, discount, and final SAR total. Pay once with an eligible checkout method. Group offers and wallet choices follow the app's existing platform visibility rules.
4. Open **My packages** from My Learning to see pending, active, completed, cancelled, and expired subscriptions and access the assigned enrollments.

The checkout expires at the earliest of the standard payment deadline, sale end, and the first selected session. The study period starts when payment settles and also limits replacement sessions. The system rechecks the complete schedule at settlement. A charge received after cancellation, expiry, a booking conflict, or successful settlement of another charge returns to the payer's wallet once.

## Pricing and refunds

- The server applies the discount to the original SAR price and rounds the final total to two decimal places. A 100% discount activates through the same schedule checks without a charge.
- A single charge funds all package enrollments. The server allocates the final price across courses in proportion to their standalone Saudi-market quotes. Remaining halalas go to the largest fractional shares, with subject ID as the tie breaker.
- Existing payout rules determine teacher earnings. The package discount comes from Qalam's share. The student's lifetime trial stays available for the existing enrollment and open-session flows.
- After payment, existing course cancellation and complaint rules apply to each course up to its remaining allocation. The payer's receipt records the total original price, discount, and amount paid.

## API

Routes are relative to `/Api/V1`. Responses use the platform `Response<T>` envelope. Detect a stale quote or duplicate purchase with HTTP 409 and the code in `meta.code`.

| Method | Route | Purpose |
| --- | --- | --- |
| GET, POST | `Admin/Packages` | List and create offers |
| GET, PUT, DELETE | `Admin/Packages/{id}` | Read, update, or soft-delete an offer. Delete takes the current `revision` query parameter |
| PATCH | `Admin/Packages/{id}/status` | Change visibility with `revision` and `isActive` |
| GET | `Admin/Packages/eligible-courses` | Find courses by `search`, `subjectId`, or `domainCode` |
| GET | `Admin/Packages/price` | Preview `originalPrice` and `discountPercent` |
| GET | `Student/Packages` and `Student/Packages/{id}` | Browse available offers. The list accepts `courseId`, `subjectId`, and `domainCode` |
| GET, POST | `Student/PackageSubscriptions` | List the authenticated payer's subscriptions or create a checkout |
| GET | `Student/PackageSubscriptions/{id}` | Read a frozen subscription and its enrollments |
| POST | `Student/PackageSubscriptions/{id}/cancel` | Cancel an unpaid checkout |
| POST | `Student/PackageSubscriptions/{id}/payment` | Pay with `card`, `wallet`, `free`, or `mock` where available |
| POST | `Student/Payments/Confirm` | Confirm gateway payment through the standard provider flow |

Create with the offer's `packageId` and `packageRevision`, a client-generated UUID `checkoutKey`, optional `primaryStudentId` and `groupStudentIds`, and `bookings` with one `courseId` and a list of `slots` per assigned course. Each slot specifies `sessionNumber`, `teacherAvailabilityId`, and `date`. An omitted primary learner resolves to the payer's own student profile. Retry an identical request with the same checkout key. Use a fresh key when booking selections change.

## Rollout

Apply the additive `AddEducationPackages` migration before deploying the updated API and frontends. On staging, verify 15% off one school subject, 20% off two school subjects, and 10% off a bundle that combines school subjects with skills. Verify the paid receipt, all enrollments, cancellation, and a standalone course checkout in Arabic and English.

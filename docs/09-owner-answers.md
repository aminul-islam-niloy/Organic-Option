# 09 Owner answers of 2026-12-25

Answers to the list "tasks that need an owner decision". The rules themselves are in
[`00-shared-rules.md`](04-business-logic/00-shared-rules.md); this page says what was answered and what follows from it.

## 1. Needed before launch

| Subject | Answer | What follows |
|---|---|---|
| Servers, web addresses of the four apps | The owner gives them later | Waiting |
| bKash merchant number | Not now | Payment goes through the SSLCommerz sandbox (BR-106) |
| Hubs | The admin creates them. A hub can also work like a shop or supershop, but customers cannot review it and it need not be public | Hubs exist (BR-96). New: **BR-107**, a hub with its own shop |
| Legal texts | Filled in later | Editor exists (BR-75). Demo text until then |
| Support phone, e-mail, opening hours | The admin sets them | Exists: Settings, Help centre (BR-83) |
| Bonus amounts | Wanted for the best riders and farmers: less commission, more orders at once, longer working time | New: **BR-108**. The bonuses for customers (BR-93) stay off until an admin enters amounts |
| Weather service | Use a free service | Exists: MET Norway, free, also for a business. It asks for a contact address of the sender; the web address of the shop can be used as soon as it is known |

## 2. Business rules

| Subject | Answer | State |
|---|---|---|
| Commission | By negotiation and signed contract, for each shop. The admin sets it, the shop can only see it | Exists (BR-86) |
| Rider's share of the delivery charge | Also by agreement. 100 % at the start; the admin can change it for one rider, for example because of the area | Exists (BR-86). The start value is 100 % |
| When the farmer gets the money | After the delivery it is in the wallet, commission already taken off. A return is taken off again. Payout once a week, sent online or as cash | New: **BR-109** once a week. The rest exists (BR-44, BR-50 to BR-52) |
| Proof of delivery | Both online: a code, given by either side. One of them offline: a photo, and the customer confirms later | BR-102, with the rider's code and the later confirmation added |
| Shops of one farmer | One | Exists (BR-60) |
| Second shop near the first | Same shop: free for small quantities, big or heavy goods cost more. Further shop: ৳10 up to 1 km, ৳20 up to 2 km, ৳30 up to 3 km | BR-98 as planned |
| Shops far apart in one cart | Several orders, each with its own rider and cash. While choosing products, always suggest the same shop or the same way | BR-99 as planned. New: suggestions, part of **BR-98** |
| The shop delivers itself | Allowed as built | Exists (BR-105) |
| Customer's list | To one shop, to the shops nearby or to a hub. The shop fills in product name, quantity and price, the customer sees the total with delivery and accepts one of the offers | Exists (BR-46, BR-105). New: the shop's own product name in the offer |

## 3. Decisions made while building (tell us when one is wrong)

- **BR-107:** the sales of a hub's own shop belong to the platform, so its commission is always 100 % and nothing goes to the wallet of the
  person who runs it. It is hidden from customers until an admin shows it. Customers reach it with "Send your list".
- **BR-108:** the rewards are worked out from the last 30 days and start with small values. Working time has no limit today; a limit exists only
  when an admin enters one.
- **BR-109:** one week means the same weekday of the next week. Riders can ask for a payout at any time, as before.
- **BR-102:** with a photo the order counts as delivered at once. The customer is asked to confirm; without that the photo stays in the admin's
  list "to look at". Payouts once a week leave enough time for a complaint.

using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// Notification texts in English and Bangla. Placeholders: {0}, {1}, ... filled by <see cref="NotificationRequest.Args"/>.
/// The text is rendered in the recipient's locale when the notification is created (CodePack Studio approach).
/// </summary>
public static class NotificationTexts
{
    private static readonly Dictionary<NotificationType, (string TitleEn, string BodyEn, string TitleBn, string BodyBn)> Texts = new()
    {
        [NotificationType.ReturnTripNew] = ("Bring goods back", "Goods of order {0} go back to the shop. You get ৳{1} for the trip.", "পণ্য ফেরত আনতে হবে", "অর্ডার {0}-এর পণ্য দোকানে ফেরত যাবে। এই ট্রিপের জন্য আপনি ৳{1} পাবেন।"),
        [NotificationType.ReturnTripAssigned] = ("Rider for your return", "{0} comes to fetch the goods of order {1}.", "ফেরতের জন্য রাইডার", "{0} অর্ডার {1}-এর পণ্য নিতে আসছেন।"),
        [NotificationType.GoodsComingBack] = ("Goods are coming back", "Goods of order {0} are on their way to your shop. Confirm when you have them.", "পণ্য ফেরত আসছে", "অর্ডার {0}-এর পণ্য আপনার দোকানে ফিরছে। হাতে পেলে নিশ্চিত করুন।"),
        [NotificationType.GoodsToConfirm] = ("Did the goods arrive?", "Goods of order {0} should be back in your shop. Please confirm it.", "পণ্য কি পৌঁছেছে?", "অর্ডার {0}-এর পণ্য এতক্ষণে আপনার দোকানে ফেরার কথা। অনুগ্রহ করে নিশ্চিত করুন।"),
        [NotificationType.CommentNew] = ("New comment", "{0} wrote a comment on \"{1}\".", "নতুন মন্তব্য", "{0} \"{1}\" লেখায় মন্তব্য করেছেন।"),
        [NotificationType.CommentAnswered] = ("Answer to your comment", "Organic Option answered your comment on \"{0}\".", "আপনার মন্তব্যের উত্তর", "\"{0}\" লেখায় আপনার মন্তব্যের উত্তর দিয়েছে অর্গানিক অপশন।"),
        [NotificationType.GoodsBack] = ("Goods are back", "{0} has the goods of order {1} again.", "পণ্য ফিরেছে", "{0} অর্ডার {1}-এর পণ্য ফেরত পেয়েছে।"),
        [NotificationType.FailedTripPaid] = ("Trip paid", "You got ৳{0} for the trip of order {1}.", "ট্রিপের টাকা", "অর্ডার {1}-এর ট্রিপের জন্য আপনি ৳{0} পেয়েছেন।"),
        [NotificationType.GoodsLossPaid] = ("Paid for lost goods", "You got ৳{0} for the goods of order {1}. They were lost or spoiled on the way.", "হারানো পণ্যের টাকা", "অর্ডার {1}-এর পণ্য পথে হারিয়ে বা নষ্ট হয়ে গেছে। এর জন্য আপনি ৳{0} পেয়েছেন।"),
        [NotificationType.PickupReminder] = ("Please go to the shop", "Order {0} is waiting for you at the shop.", "দোকানে যান", "অর্ডার {0} দোকানে আপনার অপেক্ষায় আছে।"),
        [NotificationType.RiderTooSlow] = ("Rider does not move", "The rider of order {0} has not picked it up after {1} minutes. You can give it to another rider.", "রাইডার যাচ্ছেন না", "অর্ডার {0}-এর রাইডার {1} মিনিটেও পণ্য নেননি। আপনি অন্য রাইডারকে দিতে পারেন।"),
        [NotificationType.OrderTakenBack] = ("Order given to another rider", "Order {0} was given to another rider.", "অর্ডার অন্য রাইডারকে দেওয়া হয়েছে", "অর্ডার {0} অন্য রাইডারকে দেওয়া হয়েছে।"),
        [NotificationType.DeliverAgain] = ("Please try again", "Take order {0} to the customer once more.", "আবার চেষ্টা করুন", "অর্ডার {0} আরেকবার ক্রেতার কাছে নিয়ে যান।"),
        [NotificationType.MoneyDoesNotAddUp] = ("Money does not add up", "The check of all the money found {0} differences. Look at them today.", "টাকার হিসাব মেলে না", "সব টাকার যাচাইয়ে {0}টি গরমিল পাওয়া গেছে। আজই দেখুন।"),
        [NotificationType.BackupFailed] = ("Backup failed", "Today's copy of the database and the files was not made. It is tried again every 15 minutes. Please tell the person who looks after the server.", "ব্যাকআপ হয়নি", "আজকের ডেটাবেস ও ফাইলের কপি তৈরি হয়নি। প্রতি ১৫ মিনিটে আবার চেষ্টা করা হচ্ছে। সার্ভার যিনি দেখেন তাঁকে জানান।"),
        [NotificationType.SmsLimit] = ("SMS of this month", "{0} % of the SMS of this month are used ({1} of {2}). Above the limit only sign-in codes are sent.", "এ মাসের SMS", "এ মাসের SMS-এর {0}% ব্যবহার হয়েছে ({2}টির মধ্যে {1}টি)। সীমার পরে শুধু সাইন ইন কোড যাবে।"),
        [NotificationType.CorrectionToCheck] = ("Correction to check", "{0} asks for a correction of ৳{1}. A second super admin has to say yes.", "সংশোধন যাচাই করুন", "{0} ৳{1} টাকার একটি সংশোধন চেয়েছেন। দ্বিতীয় একজন সুপার অ্যাডমিনের সম্মতি লাগবে।"),
        [NotificationType.WorkWaiting] = ("Work is waiting", "{0} things have been waiting for more than {1} hours. See the dashboard.", "কাজ অপেক্ষায় আছে", "{0}টি কাজ {1} ঘণ্টার বেশি অপেক্ষায় আছে। ড্যাশবোর্ড দেখুন।"),
        [NotificationType.ComplaintToAnswer] = ("Please answer", "The customer of order {0} is waiting for your answer to a complaint.", "উত্তর দিন", "অর্ডার {0}-এর ক্রেতা অভিযোগের উত্তরের অপেক্ষায় আছেন।"),
        [NotificationType.CertificateToCheck] = ("Certificate to check", "{0} sent the certificate \"{1}\".", "সনদ যাচাই করুন", "{0} \"{1}\" সনদ পাঠিয়েছে।"),
        [NotificationType.CertificateApproved] = ("Certificate verified", "Your certificate \"{0}\" is verified. Customers see it now.", "সনদ যাচাই হয়েছে", "আপনার \"{0}\" সনদ যাচাই হয়েছে। এখন ক্রেতারা এটি দেখতে পাবেন।"),
        [NotificationType.CertificateRejected] = ("Certificate not accepted", "Your certificate \"{0}\" was not accepted: {1}", "সনদ গ্রহণ করা হয়নি", "আপনার \"{0}\" সনদ গ্রহণ করা হয়নি: {1}"),
        [NotificationType.ProfileChangeToCheck] = ("Changed documents", "{0} sent new documents to check.", "কাগজপত্র বদলেছে", "{0} যাচাইয়ের জন্য নতুন কাগজপত্রের তথ্য পাঠিয়েছেন।"),
        [NotificationType.ProfileChangeApproved] = ("New documents accepted", "Your new documents are checked and saved.", "নতুন কাগজপত্র গৃহীত", "আপনার নতুন কাগজপত্র যাচাই করে সংরক্ষণ করা হয়েছে।"),
        [NotificationType.ProfileChangeRejected] = ("New documents not accepted", "Your new documents were not accepted: {0}", "নতুন কাগজপত্র গ্রহণ করা হয়নি", "আপনার নতুন কাগজপত্র গ্রহণ করা হয়নি: {0}"),
        [NotificationType.OrderPlaced] = ("Order placed", "Your order {0} has been placed.", "অর্ডার সম্পন্ন", "আপনার অর্ডার {0} গ্রহণ করা হয়েছে।"),
        [NotificationType.OrderNewForShop] = ("New order", "New order {0} with {1} item(s).", "নতুন অর্ডার", "নতুন অর্ডার {0}, {1}টি পণ্য।"),
        [NotificationType.OrderRiderAssigned] = ("Rider assigned", "Rider {1} is assigned to order {0}.", "রাইডার নির্ধারিত", "অর্ডার {0}-এর জন্য রাইডার {1} নির্ধারিত হয়েছে।"),
        [NotificationType.OrderReleased] = ("Picked up", "{1} handed over its part of order {0}.", "পিকআপ সম্পন্ন", "{1} অর্ডার {0}-এর পণ্য হস্তান্তর করেছে।"),
        [NotificationType.OrderOnDelivery] = ("On the way", "Your order {0} is on the way.", "পথে আছে", "আপনার অর্ডার {0} পথে আছে।"),
        [NotificationType.OrderDelivered] = ("Delivered", "Order {0} has been delivered.", "ডেলিভারি সম্পন্ন", "অর্ডার {0} ডেলিভারি সম্পন্ন হয়েছে।"),
        [NotificationType.OrderCancelled] = ("Order cancelled", "Order {0} was cancelled.", "অর্ডার বাতিল", "অর্ডার {0} বাতিল করা হয়েছে।"),
        [NotificationType.OrderDeliveryFailed] = ("Delivery failed", "Delivery of order {0} failed: {1}", "ডেলিভারি ব্যর্থ", "অর্ডার {0}-এর ডেলিভারি ব্যর্থ: {1}"),
        [NotificationType.OrderAcceptedByShop] = ("Shop confirmed", "{1} confirmed order {0} and is preparing it.", "দোকান নিশ্চিত করেছে", "{1} অর্ডার {0} নিশ্চিত করেছে এবং প্রস্তুত করছে।"),
        [NotificationType.OrderNotAccepted] = ("Order not confirmed", "{1} could not take order {0}, so it was cancelled. {2}", "অর্ডার নিশ্চিত হয়নি", "{1} অর্ডার {0} নিতে পারেনি, তাই এটি বাতিল করা হয়েছে। {2}"),
        [NotificationType.CancelRequested] = ("Cancel requested", "The customer asks to cancel order {0}: {1}", "বাতিলের অনুরোধ", "গ্রাহক অর্ডার {0} বাতিল করতে চান: {1}"),
        [NotificationType.CancelRequestDeclined] = ("Cancel request declined", "Your order {0} goes ahead: {1}", "বাতিলের অনুরোধ গৃহীত হয়নি", "আপনার অর্ডার {0} চলবে: {1}"),
        [NotificationType.CancelRequestExpired] = ("Cancel request not answered", "No answer in time, so order {0} goes ahead.", "বাতিলের অনুরোধের উত্তর আসেনি", "সময়মতো উত্তর না আসায় অর্ডার {0} চলবে।"),
        [NotificationType.OrderRiderChanged] = ("Finding a new rider", "The rider of order {0} had to stop. We are finding another rider.", "নতুন রাইডার খোঁজা হচ্ছে", "অর্ডার {0}-এর রাইডার থামতে বাধ্য হয়েছেন। আমরা অন্য রাইডার খুঁজছি।"),
        [NotificationType.ComplaintCreated] = ("New complaint", "Complaint about order {0}: {1}", "নতুন অভিযোগ", "অর্ডার {0} নিয়ে অভিযোগ: {1}"),
        [NotificationType.ComplaintAnswered] = ("Shop answered a complaint", "{1} answered the complaint about order {0}: {2}", "দোকান অভিযোগের উত্তর দিয়েছে", "{1} অর্ডার {0}-এর অভিযোগের উত্তর দিয়েছে: {2}"),
        [NotificationType.ComplaintResolved] = ("Complaint resolved", "Your complaint about order {0} is resolved. Refund ৳{1}.", "অভিযোগের সমাধান হয়েছে", "অর্ডার {0}-এর অভিযোগের সমাধান হয়েছে। ফেরত ৳{1}।"),
        [NotificationType.ComplaintRejected] = ("Complaint not accepted", "Your complaint about order {0} was not accepted: {1}", "অভিযোগ গৃহীত হয়নি", "অর্ডার {0}-এর অভিযোগ গৃহীত হয়নি: {1}"),
        [NotificationType.ReturnApproved] = ("Return approved", "The return for order {0} is approved. The goods go back to {1}.", "ফেরত অনুমোদিত", "অর্ডার {0}-এর ফেরত অনুমোদিত। পণ্য {1}-এ ফেরত যাবে।"),
        [NotificationType.ShopFined] = ("Fine", "Your shop was fined ৳{1} for order {0}: {2}", "জরিমানা", "অর্ডার {0}-এর জন্য আপনার দোকানকে ৳{1} জরিমানা করা হয়েছে: {2}"),
        [NotificationType.HandOverDue] = ("Hand over now — fresh goods", "Order {0} has fresh or cold goods: please pack it and hand it over now.", "এখনই হস্তান্তর করুন — তাজা পণ্য", "অর্ডার {0}-এ তাজা বা ঠান্ডা পণ্য আছে: দয়া করে এখনই প্যাক করে পাঠিয়ে দিন।"),
        [NotificationType.ShopSuspended] = ("Shop suspended", "{0} is suspended after repeated complaints. Contact us.", "দোকান স্থগিত", "বারবার অভিযোগের কারণে {0} স্থগিত করা হয়েছে। আমাদের সাথে যোগাযোগ করুন।"),
        [NotificationType.OrderNoRiderFound] = ("Finding a rider", "We are still looking for a rider for order {0}.", "রাইডার খোঁজা হচ্ছে", "অর্ডার {0}-এর জন্য রাইডার খোঁজা হচ্ছে।"),
        [NotificationType.PaymentRefunded] = ("Money sent back", "৳{1} for order {0} was sent back to you. Reference: {2}", "টাকা ফেরত পাঠানো হয়েছে", "অর্ডার {0}-এর ৳{1} আপনাকে ফেরত পাঠানো হয়েছে। রেফারেন্স: {2}"),
        [NotificationType.RiderSearchStopped] = ("Rider search stopped", "No rider was found for order {0} after {1} tries. Assign a rider or start the search again.", "রাইডার খোঁজা বন্ধ হয়েছে", "{1} বার চেষ্টার পরেও অর্ডার {0}-এর জন্য রাইডার পাওয়া যায়নি। রাইডার নির্ধারণ করুন বা আবার খোঁজা শুরু করুন।"),
        [NotificationType.PaymentSucceeded] = ("Payment received", "Payment for order {0} was successful.", "পেমেন্ট সম্পন্ন", "অর্ডার {0}-এর পেমেন্ট সফল হয়েছে।"),
        [NotificationType.PaymentToCheck] = ("Check a bKash payment", "৳{1} for order {0}, transaction ID {2}. Look it up in the bKash app, then confirm or reject it.", "বিকাশ পেমেন্ট যাচাই করুন", "অর্ডার {0}-এর জন্য ৳{1}, ট্রানজ্যাকশন আইডি {2}। বিকাশ অ্যাপে মিলিয়ে দেখে নিশ্চিত বা বাতিল করুন।"),
        [NotificationType.PaymentCheckDue] = ("Payments wait for a check", "{0} bKash payment(s) wait for more than {1} hour(s). These orders cannot start before you check them.", "পেমেন্ট যাচাই বাকি", "{0}টি বিকাশ পেমেন্ট {1} ঘণ্টার বেশি সময় ধরে অপেক্ষায় আছে। যাচাই না করলে অর্ডারগুলো শুরু হবে না।"),
        [NotificationType.PaymentRisky] = ("Risky payment", "SSLCommerz marked the payment of ৳{1} for order {0} as risky. Call the customer, then confirm or reject it.", "ঝুঁকিপূর্ণ পেমেন্ট", "এসএসএলকমার্জ অর্ডার {0}-এর ৳{1} পেমেন্টটি ঝুঁকিপূর্ণ বলে চিহ্নিত করেছে। ক্রেতাকে ফোন করে নিশ্চিত বা বাতিল করুন।"),
        [NotificationType.RefundRefused] = ("A refund did not arrive", "SSLCommerz stopped the refund of ৳{1} for order {0}. Send it again or pay it back by hand.", "টাকা ফেরত যায়নি", "এসএসএলকমার্জ অর্ডার {0}-এর ৳{1} ফেরত বন্ধ করেছে। আবার পাঠান অথবা হাতে ফেরত দিন।"),
        [NotificationType.PaymentRejected] = ("We could not confirm your payment", "Order {0}: please check your bKash payment and send the transaction ID again. Reason: {1}", "আপনার পেমেন্ট নিশ্চিত করা যায়নি", "অর্ডার {0}: বিকাশ পেমেন্ট মিলিয়ে দেখে ট্রানজ্যাকশন আইডি আবার পাঠান। কারণ: {1}"),
        [NotificationType.ShopOnTheWay] = ("The shop is on the way", "{1} is bringing your order {0} itself. Tell the delivery code from the order page only when you have the goods.", "দোকান রওনা হয়েছে", "{1} নিজেই আপনার অর্ডার {0} নিয়ে আসছে। পণ্য হাতে পেয়ে তবেই অর্ডারের পাতায় থাকা ডেলিভারি কোডটি বলুন।"),
        [NotificationType.OrderTakenFromHub] = ("Taken from the hub", "The rider took your goods for order {0} at the hub {1}.", "হাব থেকে নেওয়া হয়েছে", "অর্ডার {0}-এর জন্য আপনার পণ্য রাইডার {1} হাব থেকে নিয়েছেন।"),
        [NotificationType.OrderTakenFromShop] = ("Taken by the rider", "The rider confirmed taking your goods for order {0}.", "রাইডার পণ্য নিয়েছেন", "অর্ডার {0}-এর জন্য আপনার পণ্য রাইডার নিয়েছেন বলে জানিয়েছেন।"),
        [NotificationType.DeliveryProofToCheck] = ("Delivery to look at", "Please look at the confirmation of order {0}.", "ডেলিভারি যাচাই করুন", "অর্ডার {0}-এর ডেলিভারির নিশ্চিতকরণ দেখে নিন।"),
        [NotificationType.ConfirmGoodsReceived] = ("Did you get your order?", "Order {0} was confirmed with a photo. Please confirm that you have the goods. If you do not have them, report a problem on the order page.", "অর্ডারটি পেয়েছেন?", "অর্ডার {0} ছবি দিয়ে নিশ্চিত করা হয়েছে। পণ্য পেয়ে থাকলে নিশ্চিত করুন। না পেলে অর্ডারের পাতা থেকে সমস্যা জানান।"),
        [NotificationType.DeliveryConfirmedByCustomer] = ("Delivery done", "The customer confirmed order {0} with your code. Cash to collect: ৳{1}.", "ডেলিভারি সম্পন্ন", "ক্রেতা আপনার কোড দিয়ে অর্ডার {0} নিশ্চিত করেছেন। সংগ্রহের টাকা: ৳{1}।"),
        [NotificationType.TopShopWon] = ("You are one of our best shops", "Thank you for your good work! Your commission is {0} percentage points lower until {1}, and longer while you stay this good.", "আপনি আমাদের সেরা দোকানগুলোর একটি", "ভালো কাজের জন্য ধন্যবাদ! {1} পর্যন্ত আপনার কমিশন {0} শতাংশ পয়েন্ট কম। এমন ভালো থাকলে আরও বেশি দিন।"),
        [NotificationType.TopShopEnded] = ("Lower commission is over", "Your agreed commission counts again. Your shop page shows what is missing to be one of the best shops again.", "কম কমিশনের সময় শেষ", "এখন আবার চুক্তির কমিশন চলবে। আবার সেরা দোকান হতে কী বাকি, তা দোকানের পাতায় দেখুন।"),
        [NotificationType.TopRiderWon] = ("You are one of our best riders", "Thank you for your good work! Until {0} you have extra advantages, and longer while you stay this good. Your profile shows them.", "আপনি আমাদের সেরা রাইডারদের একজন", "ভালো কাজের জন্য ধন্যবাদ! {0} পর্যন্ত আপনি বাড়তি সুবিধা পাবেন। এমন ভালো থাকলে আরও বেশি দিন। সুবিধাগুলো প্রোফাইলে দেখুন।"),
        [NotificationType.TopRiderEnded] = ("Extra advantages are over", "Your profile shows what is missing to be one of the best riders again.", "বাড়তি সুবিধার সময় শেষ", "আবার সেরা রাইডার হতে কী বাকি, তা প্রোফাইলে দেখুন।"),
        [NotificationType.HubShopManager] = ("You run a hub shop", "You run the shop of the hub {0} now. Sign in to the farmer app to see customers' lists and orders.", "আপনি হাবের দোকান চালাবেন", "এখন থেকে {0} হাবের দোকানটি আপনি চালাবেন। ক্রেতাদের তালিকা ও অর্ডার দেখতে কৃষক অ্যাপে সাইন ইন করুন।"),
        [NotificationType.HubShopManagerEnded] = ("Hub shop handed over", "Somebody else runs the shop of the hub {0} now. Thank you for your work.", "হাবের দোকান হস্তান্তর হয়েছে", "এখন থেকে {0} হাবের দোকানটি অন্য একজন চালাবেন। আপনার কাজের জন্য ধন্যবাদ।"),
        [NotificationType.OfferCreated] = ("New delivery offer", "Pickup at {0}, earn ৳{1}. Respond within {2} seconds.", "নতুন ডেলিভারি অফার", "{0} থেকে পিকআপ, আয় ৳{1}। {2} সেকেন্ডের মধ্যে সাড়া দিন।"),
        [NotificationType.SameWayOffer] = ("An order on your way", "+৳{0} · {1} m from your way · {2} kg. Take it along within {3} seconds, or simply ride on.", "আপনার পথে একটি অর্ডার", "+৳{0} · আপনার পথ থেকে {1} মিটার · {2} কেজি। {3} সেকেন্ডের মধ্যে সাথে নিন, না হলে এগিয়ে যান।"),
        [NotificationType.OfferWithdrawn] = ("Offer closed", "The delivery offer is no longer available.", "অফার বন্ধ", "ডেলিভারি অফারটি আর পাওয়া যাচ্ছে না।"),
        [NotificationType.ProductExpiring] = ("Selling time ends soon", "{0} stops selling at {1}. Sell it, add a discount or extend the time.", "বিক্রির সময় শেষ হয়ে আসছে", "{0} বিক্রি বন্ধ হবে {1}। বিক্রি করুন, ছাড় দিন বা সময় বাড়ান।"),
        [NotificationType.ProductBlocked] = ("Product blocked", "Our team blocked {0}: {1}", "পণ্য ব্লক করা হয়েছে", "আমাদের টিম {0} ব্লক করেছে: {1}"),
        [NotificationType.ProductUnblocked] = ("Product back on sale", "{0} is visible to customers again.", "পণ্য আবার বিক্রিতে", "{0} আবার ক্রেতারা দেখতে পাচ্ছেন।"),
        [NotificationType.SupportAnswered] = ("Customer service answered", "{0}: {1}", "কাস্টমার সার্ভিস উত্তর দিয়েছে", "{0}: {1}"),
        [NotificationType.SupportWaiting] = ("Help request", "{0} wrote: {1}", "সহায়তার অনুরোধ", "{0} লিখেছেন: {1}"),
        [NotificationType.SupportAssigned] = ("Help request for you", "{0}: {1}", "আপনার জন্য সহায়তার অনুরোধ", "{0}: {1}"),
        [NotificationType.LowStock] = ("Low stock", "Only {1} left of {0}.", "স্টক কমে গেছে", "{0} আর মাত্র {1} বাকি।"),
        [NotificationType.SaleStarted] = ("On sale now", "{0} costs only ৳{1} until {2}.", "এখন সেলে", "{0} এখন মাত্র ৳{1}, চলবে {2} পর্যন্ত।"),
        [NotificationType.SaleEnded] = ("Your sale is over", "The sale of {0} is over. Sold at the sale price: {1}.", "আপনার সেল শেষ", "{0}-এর সেল শেষ হয়েছে। সেলের দামে বিক্রি: {1}।"),
        [NotificationType.SaleCampaignOpen] = ("Join a campaign", "{0}: add your products until {1}.", "ক্যাম্পেইনে যোগ দিন", "{0}: {1} পর্যন্ত আপনার পণ্য যোগ করতে পারবেন।"),
        [NotificationType.RiderNearby] = ("Your rider is close", "{0} is almost at your door with order {1}. Keep your phone near you.", "রাইডার কাছাকাছি", "{0} অর্ডার {1} নিয়ে প্রায় পৌঁছে গেছেন। ফোনটি কাছে রাখুন।"),
        [NotificationType.ShopApproved] = ("Shop approved", "{0} is live — customers can order now.", "দোকান অনুমোদিত", "{0} চালু হয়েছে — ক্রেতারা এখন অর্ডার করতে পারবেন।"),
        [NotificationType.ShopSuspendedByAdmin] = ("Shop suspended", "Our team suspended {0}: {1}", "দোকান স্থগিত", "আমাদের টিম {0} স্থগিত করেছে: {1}"),
        [NotificationType.ShopReactivated] = ("Shop active again", "{0} is open for orders again.", "দোকান আবার চালু", "{0} আবার অর্ডারের জন্য চালু হয়েছে।"),
        [NotificationType.ProductEditedByAdmin] = ("Product corrected", "Our team updated {0}: {1}", "পণ্যের তথ্য সংশোধন", "আমাদের টিম {0}-এর তথ্য হালনাগাদ করেছে: {1}"),
        [NotificationType.WithdrawalRequested] = ("Withdrawal request", "New withdrawal request of ৳{0}.", "উত্তোলনের অনুরোধ", "৳{0} উত্তোলনের নতুন অনুরোধ।"),
        [NotificationType.WithdrawalApproved] = ("Withdrawal approved", "Your withdrawal of ৳{0} was approved.", "উত্তোলন অনুমোদিত", "আপনার ৳{0} উত্তোলন অনুমোদিত হয়েছে।"),
        [NotificationType.WithdrawalPaid] = ("Withdrawal paid", "৳{0} has been paid to you.", "উত্তোলন পরিশোধিত", "আপনাকে ৳{0} পরিশোধ করা হয়েছে।"),
        [NotificationType.WithdrawalRejected] = ("Withdrawal rejected", "Your withdrawal of ৳{0} was rejected: {1}", "উত্তোলন প্রত্যাখ্যাত", "আপনার ৳{0} উত্তোলন প্রত্যাখ্যাত: {1}"),
        [NotificationType.CashDepositSubmitted] = ("Cash deposit", "A rider submitted a cash deposit of ৳{0}.", "নগদ জমা", "একজন রাইডার ৳{0} নগদ জমা দিয়েছেন।"),
        [NotificationType.CashDepositConfirmed] = ("Deposit confirmed", "Your cash deposit of ৳{0} was confirmed.", "জমা নিশ্চিত", "আপনার ৳{0} নগদ জমা নিশ্চিত হয়েছে।"),
        [NotificationType.CashDepositRejected] = ("Deposit rejected", "Your cash deposit of ৳{0} was rejected.", "জমা প্রত্যাখ্যাত", "আপনার ৳{0} নগদ জমা প্রত্যাখ্যাত হয়েছে।"),
        [NotificationType.InviteBonus] = ("Bonus for your invitation", "Your friend's first order is done. ৳{0} is in your wallet for your next order.", "আমন্ত্রণের বোনাস", "আপনার বন্ধুর প্রথম অর্ডার শেষ হয়েছে। পরের অর্ডারের জন্য আপনার ওয়ালেটে ৳{0} যোগ হয়েছে।"),
        [NotificationType.WelcomeBonus] = ("Your welcome bonus", "Thank you for your first order. ৳{0} is in your wallet for the next one.", "আপনার স্বাগত বোনাস", "প্রথম অর্ডারের জন্য ধন্যবাদ। পরের অর্ডারের জন্য আপনার ওয়ালেটে ৳{0} যোগ হয়েছে।"),
        [NotificationType.LoyaltyBonus] = ("Bonus for your orders", "You order often, thank you. ৳{0} is in your wallet for your next order.", "নিয়মিত অর্ডারের বোনাস", "নিয়মিত অর্ডার করার জন্য ধন্যবাদ। পরের অর্ডারের জন্য আপনার ওয়ালেটে ৳{0} যোগ হয়েছে।"),
        [NotificationType.WalletCredited] = ("Wallet credited", "৳{0} was added to your wallet for order {1}.", "ওয়ালেটে জমা", "অর্ডার {1}-এর জন্য আপনার ওয়ালেটে ৳{0} যোগ হয়েছে।"),
        [NotificationType.VerificationApproved] = ("Account approved", "Your {0} account has been approved.", "অ্যাকাউন্ট অনুমোদিত", "আপনার {0} অ্যাকাউন্ট অনুমোদিত হয়েছে।"),
        [NotificationType.VerificationRejected] = ("Account not approved", "Your {0} account was not approved: {1}", "অ্যাকাউন্ট অনুমোদিত হয়নি", "আপনার {0} অ্যাকাউন্ট অনুমোদিত হয়নি: {1}"),
        [NotificationType.AccountSuspendedWithReason] = ("Account suspended", "Your account has been suspended: {0}", "অ্যাকাউন্ট স্থগিত", "আপনার অ্যাকাউন্ট স্থগিত করা হয়েছে: {0}"),
        [NotificationType.AccountReactivated] = ("Account active again", "Your account is active again. Welcome back!", "অ্যাকাউন্ট আবার সক্রিয়", "আপনার অ্যাকাউন্ট আবার সক্রিয় হয়েছে। আবার স্বাগতম!"),
        [NotificationType.AccountSuspended] = ("Account suspended", "Your account has been suspended.", "অ্যাকাউন্ট স্থগিত", "আপনার অ্যাকাউন্ট স্থগিত করা হয়েছে।"),
        [NotificationType.CommissionChanged] = ("Commission changes", "Your shop's commission changes from {0}% to {1}% on {2}. Please sign the agreement.", "কমিশন বদলাচ্ছে", "{2} থেকে আপনার দোকানের কমিশন {0}%-এর বদলে {1}% হবে। চুক্তিপত্রে স্বাক্ষর করুন।"),
        [NotificationType.RiderShareChanged] = ("Your share changes", "Your share of the delivery charge changes from {0}% to {1}% on {2}. Please sign the agreement.", "আপনার অংশ বদলাচ্ছে", "{2} থেকে ডেলিভারি চার্জে আপনার অংশ {0}%-এর বদলে {1}% হবে। চুক্তিপত্রে স্বাক্ষর করুন।"),
        [NotificationType.AgreementToSign] = ("New agreement", "There is a new version of the agreement. Read and sign it before {0}.", "নতুন চুক্তিপত্র", "চুক্তিপত্রের নতুন সংস্করণ এসেছে। {0}-এর আগে পড়ে স্বাক্ষর করুন।"),
        [NotificationType.AgreementSigned] = ("Agreement signed", "You signed version {0} of the agreement with {1}%. You can open it at any time.", "চুক্তিপত্রে স্বাক্ষর হয়েছে", "আপনি চুক্তিপত্রের সংস্করণ {0}-এ {1}% হারে স্বাক্ষর করেছেন। যেকোনো সময় এটি খুলে দেখতে পারবেন।"),
        [NotificationType.AgreementPaused] = ("Sign the agreement to go on", "{0} is paused because the agreement is not signed. It goes on as soon as you sign.", "চালু রাখতে চুক্তিপত্রে স্বাক্ষর করুন", "চুক্তিপত্রে স্বাক্ষর না থাকায় {0} এখন বন্ধ আছে। স্বাক্ষর করলেই আবার চালু হবে।"),
        [NotificationType.ComplaintDecidedForShop] = ("Decision on order {0}", "Our team decided about the customer's complaint: {1}", "অর্ডার {0} নিয়ে সিদ্ধান্ত", "ক্রেতার অভিযোগ নিয়ে আমাদের টিমের সিদ্ধান্ত: {1}"),
        [NotificationType.OrderScheduledForShop] = ("New order for later", "Order {0} with {1} item(s) is to be delivered from {2}. Accept it now, pack it later.", "পরের জন্য নতুন অর্ডার", "অর্ডার {0}, পণ্য {1}টি, ডেলিভারি {2} থেকে। এখন গ্রহণ করুন, পরে প্যাক করুন।"),
        [NotificationType.OrderPackNow] = ("Pack order {0} now", "The delivery starts at {1}. We are looking for a rider.", "অর্ডার {0} এখন প্যাক করুন", "ডেলিভারি শুরু {1}। আমরা রাইডার খুঁজছি।"),
        [NotificationType.OrderRequestNew] = ("New request", "A customer near you is looking for {0}. Send your price before {1}.", "নতুন অনুরোধ", "কাছের একজন ক্রেতা {0} খুঁজছেন। {1}-এর আগে আপনার দাম পাঠান।"),
        [NotificationType.OrderRequestQuoted] = ("New offer", "{0} offers your list {1} for ৳{2} with delivery.", "নতুন অফার", "{0} আপনার তালিকা {1} ডেলিভারিসহ ৳{2} টাকায় দিতে চায়।"),
        [NotificationType.OrderRequestOrdered] = ("Your list is ordered", "{0} gives everything on your list {1} at your prices. It is order {2} now.", "আপনার তালিকা অর্ডার হয়েছে", "{0} আপনার তালিকা {1}-এর সব পণ্য আপনার দামেই দিচ্ছে। এটি এখন অর্ডার {2}।"),
        [NotificationType.OrderRequestAccepted] = ("Offer accepted", "The customer accepted your offer for {0}. Pack order {1}.", "অফার গৃহীত", "ক্রেতা {0}-এর জন্য আপনার অফার নিয়েছেন। অর্ডার {1} প্যাক করুন।"),
        [NotificationType.OrderRequestQuoteLost] = ("Offer not chosen", "The customer chose another shop for {0}.", "অফার বেছে নেওয়া হয়নি", "ক্রেতা {0}-এর জন্য অন্য দোকান বেছে নিয়েছেন।"),
        [NotificationType.OrderRequestExpired] = ("Request ended", "The time for your list {0} is over. You can send it again.", "অনুরোধের সময় শেষ", "আপনার তালিকা {0}-এর সময় শেষ। আবার পাঠাতে পারেন।"),
        [NotificationType.OrderRequestCancelled] = ("Request cancelled", "The request {0} was cancelled. {1}", "অনুরোধ বাতিল", "অনুরোধ {0} বাতিল করা হয়েছে। {1}"),
        [NotificationType.General] = ("{0}", "{1}", "{0}", "{1}")
    };

    /// <summary>Arguments as stored on <c>Notification.Args</c> (invariant strings).</summary>
    /// <remarks>Times are kept as ISO 8601 (UTC) and shown in Dhaka time in the reader's language.</remarks>
    public static string[] ArgStrings(IReadOnlyList<object?> args) =>
        args.Select(x => x switch
        {
            null => string.Empty,
            DateTimeOffset at => at.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture),
            DateOnly day => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            // Whole amounts without decimals, money with two, quantities like 2.125 kg as they are.
            decimal d => d.ToString(d == Math.Round(d) ? "0" : d == Math.Round(d, 2) ? "0.00" : "0.###", System.Globalization.CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => x.ToString() ?? string.Empty
        }).ToArray();

    /// <summary>Renders a stored notification in <paramref name="locale"/>; null when it has no stored arguments (old rows).</summary>
    public static (string Title, string Body)? RenderStored(NotificationType type, string locale, string? argsJson)
    {
        if (argsJson is null) return null;
        try
        {
            var args = System.Text.Json.JsonSerializer.Deserialize<string[]>(argsJson) ?? Array.Empty<string>();
            return Render(type, locale, args);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    public static (string Title, string Body) Render(NotificationType type, string locale, IReadOnlyList<object?> args)
    {
        if (!Texts.TryGetValue(type, out var t))
            t = Texts[NotificationType.General];
        var bangla = locale == "bn";
        var a = args.Select((x, i) => (type, i) switch
        {
            (NotificationType.PaymentRefunded or NotificationType.PaymentToCheck, 2) => (object)(x?.ToString() ?? string.Empty), // a payment reference stays exactly as written, also when it is only digits
            (NotificationType.VerificationApproved or NotificationType.VerificationRejected, 0) => AccountName(x?.ToString() ?? string.Empty, bangla),
            (NotificationType.ComplaintDecidedForShop, 1) => ComplaintDecisionText.Render(x?.ToString() ?? string.Empty, bangla),
            _ => Localize(x?.ToString() ?? string.Empty, bangla)
        }).ToArray();
        string F(string format) => a.Length == 0 ? format : string.Format(System.Globalization.CultureInfo.InvariantCulture, format, a);
        return bangla ? (F(t.TitleBn), F(t.BodyBn)) : (F(t.TitleEn), F(t.BodyEn));
    }

    /// <summary>"farmer" / "rider" as stored → the word in the reader's language.</summary>
    private static string AccountName(string value, bool bangla) =>
        bangla && Enum.TryParse<AppType>(value, ignoreCase: true, out var app) ? Shared.Enums.EnumCatalogue.Label(app, "bn") : value;

    /// <summary>ISO times → Dhaka time in the reader's language; ISO days → written days; plain numbers → Bangla digits in bn. Other text
    /// (names, order numbers) stays as written.</summary>
    private static string Localize(string value, bool bangla)
    {
        if (value.Length >= 20 && value[4] == '-' && value[10] == 'T'
            && DateTimeOffset.TryParseExact(value, "o", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var at))
            return Common.BangladeshTime.Format(at, bangla);
        if (value.Length == 10 && value[4] == '-' && DateOnly.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var day))
            return Common.BangladeshTime.Day(day.ToDateTime(TimeOnly.MinValue), bangla);
        return bangla && NumberOnly.IsMatch(value) ? Common.BangladeshTime.Digits(value, true) : value;
    }

    private static readonly System.Text.RegularExpressions.Regex NumberOnly = new(@"^\d+(\.\d+)?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
}

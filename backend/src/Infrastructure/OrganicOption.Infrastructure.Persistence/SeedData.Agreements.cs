using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Infrastructure.Persistence;

/// <summary>
/// BR-86 first agreement texts (en + bn, markdown). They are samples: the owner replaces them with a new version in the admin
/// app after a lawyer has checked it.
/// </summary>
internal static partial class SeedData
{
    public static IEnumerable<AgreementText> AgreementTexts() => new[]
    {
        AgreementSample(1, AgreementParty.Farmer, "Seller agreement", "বিক্রেতার চুক্তিপত্র", FarmerAgreementEn, FarmerAgreementBn),
        AgreementSample(2, AgreementParty.Rider, "Rider agreement", "রাইডারের চুক্তিপত্র", RiderAgreementEn, RiderAgreementBn)
    };

    private static AgreementText AgreementSample(int n, AgreementParty party, string titleEn, string titleBn, string bodyEn, string bodyBn) => new()
    {
        Id = Id(23, n), Party = party, Version = 1, TitleEn = titleEn, TitleBn = titleBn, BodyEn = bodyEn, BodyBn = bodyBn,
        PublishedAt = SeedTime, ValidFrom = SeedTime, CreatedBy = "SYSTEM", CreatedDateTime = SeedTime
    };

    private const string FarmerAgreementEn = """
        **Sample text. Replace it with your own agreement and have a lawyer check it before you use it.**

        This agreement is between Organic Option and {name}, owner of the shop {business}. It is made on {date}.

        ## 1. Selling
        - The seller offers goods that the seller grows, makes or keeps, with a correct description, price and unit.
        - The seller accepts or rejects each order in time and hands the goods to the rider fresh, clean and complete.
        - Goods that the law forbids are not offered.

        ## 2. Commission
        - Organic Option keeps {percent}% of the price the customer pays for the goods, after discounts. The delivery charge is not part of it.
        - The rest is added to the seller's wallet when the order is delivered.
        - Organic Option may change the percent. A higher percent begins only after notice in the app, and it never applies to orders that were delivered before.

        ## 3. Payment
        - The seller can withdraw the wallet balance to a mobile account or bank account. The smallest amount is shown in the app.
        - Refunds and fines for wrong, bad or missing goods are taken from the wallet.

        ## 4. Quality and complaints
        - The seller answers customer complaints in the app. Organic Option decides when the two sides do not agree.
        - After repeated complaints Organic Option may pause the shop.

        ## 5. End of the agreement
        - Each side can end this agreement at any time. Open orders are finished first, and the wallet balance is paid out.

        ## 6. Law
        - The law of Bangladesh applies to this agreement.
        """;

    private const string FarmerAgreementBn = """
        **এটি একটি নমুনা। ব্যবহারের আগে নিজের চুক্তির লেখা বসান এবং একজন আইনজীবীকে দিয়ে যাচাই করিয়ে নিন।**

        এই চুক্তি অর্গানিক অপশন এবং {business} দোকানের মালিক {name}-এর মধ্যে। চুক্তির তারিখ {date}।

        ## ১. বিক্রি
        - বিক্রেতা নিজের উৎপাদিত, তৈরি বা সংরক্ষিত পণ্য সঠিক বিবরণ, দাম ও এককসহ বিক্রি করবেন।
        - বিক্রেতা সময়মতো প্রতিটি অর্ডার গ্রহণ বা বাতিল করবেন এবং তাজা, পরিষ্কার ও সম্পূর্ণ পণ্য রাইডারের হাতে দেবেন।
        - আইনে নিষিদ্ধ কোনো পণ্য বিক্রি করা যাবে না।

        ## ২. কমিশন
        - ছাড় বাদে ক্রেতা পণ্যের জন্য যে দাম দেন, তার {percent}% অর্গানিক অপশন কমিশন হিসেবে রাখবে। ডেলিভারি চার্জ এর মধ্যে পড়ে না।
        - বাকি টাকা অর্ডার ডেলিভারি হলে বিক্রেতার ওয়ালেটে জমা হবে।
        - অর্গানিক অপশন কমিশনের হার বদলাতে পারে। হার বাড়লে অ্যাপে আগে জানানো হবে, আর আগে ডেলিভারি হওয়া অর্ডারে তা কখনো প্রযোজ্য হবে না।

        ## ৩. টাকা পরিশোধ
        - বিক্রেতা ওয়ালেটের টাকা মোবাইল অ্যাকাউন্ট বা ব্যাংক অ্যাকাউন্টে তুলতে পারবেন। সর্বনিম্ন পরিমাণ অ্যাপে দেখানো থাকে।
        - ভুল, খারাপ বা কম পণ্যের জন্য রিফান্ড ও জরিমানা ওয়ালেট থেকে কাটা হবে।

        ## ৪. মান ও অভিযোগ
        - বিক্রেতা অ্যাপে ক্রেতার অভিযোগের উত্তর দেবেন। দুই পক্ষ একমত না হলে অর্গানিক অপশন সিদ্ধান্ত দেবে।
        - বারবার অভিযোগ এলে অর্গানিক অপশন দোকান সাময়িকভাবে বন্ধ করতে পারে।

        ## ৫. চুক্তির সমাপ্তি
        - যেকোনো পক্ষ যেকোনো সময় এই চুক্তি শেষ করতে পারে। তার আগে চলমান অর্ডার শেষ করা হবে এবং ওয়ালেটের টাকা পরিশোধ করা হবে।

        ## ৬. আইন
        - এই চুক্তিতে বাংলাদেশের আইন প্রযোজ্য।
        """;

    private const string RiderAgreementEn = """
        **Sample text. Replace it with your own agreement and have a lawyer check it before you use it.**

        This agreement is between Organic Option and the rider {name}. It is made on {date}.

        ## 1. Deliveries
        - The rider decides when to go online and which offers to take.
        - An accepted delivery is brought to the customer on the shortest sensible way, and the goods are kept clean, dry and cool.
        - The rider follows the traffic law and has a valid driving licence and papers for a motor vehicle.

        ## 2. Pay
        - The rider receives {percent}% of the delivery charge of each delivered order. The app shows the amount before the rider accepts.
        - The amount is added to the rider's wallet when the order is delivered.
        - Organic Option may change the percent. A lower percent begins only after notice in the app, and it never applies to deliveries that were already taken.

        ## 3. Cash
        - Money that customers pay in cash belongs to Organic Option. The rider deposits it on time and does not keep more than the limit shown in the app.

        ## 4. Damage and safety
        - The rider reports an accident, a loss or damaged goods in the app at once.
        - The rider answers for goods and cash that are lost through the rider's own fault.

        ## 5. End of the agreement
        - Each side can end this agreement at any time. The cash is handed over first, and the wallet balance is paid out.

        ## 6. Law
        - The law of Bangladesh applies to this agreement.
        """;

    private const string RiderAgreementBn = """
        **এটি একটি নমুনা। ব্যবহারের আগে নিজের চুক্তির লেখা বসান এবং একজন আইনজীবীকে দিয়ে যাচাই করিয়ে নিন।**

        এই চুক্তি অর্গানিক অপশন এবং রাইডার {name}-এর মধ্যে। চুক্তির তারিখ {date}।

        ## ১. ডেলিভারি
        - কখন অনলাইনে আসবেন এবং কোন অফার নেবেন, তা রাইডার নিজেই ঠিক করবেন।
        - গ্রহণ করা ডেলিভারি সুবিধাজনক সবচেয়ে ছোট পথে ক্রেতার কাছে পৌঁছাতে হবে। পণ্য পরিষ্কার, শুকনো ও ঠান্ডা রাখতে হবে।
        - রাইডার ট্রাফিক আইন মেনে চলবেন। মোটরযানের জন্য বৈধ ড্রাইভিং লাইসেন্স ও কাগজপত্র থাকতে হবে।

        ## ২. আয়
        - প্রতিটি ডেলিভারি হওয়া অর্ডারের ডেলিভারি চার্জের {percent}% রাইডার পাবেন। অফার নেওয়ার আগেই অ্যাপে টাকার পরিমাণ দেখানো হয়।
        - অর্ডার ডেলিভারি হলে টাকা রাইডারের ওয়ালেটে জমা হবে।
        - অর্গানিক অপশন এই হার বদলাতে পারে। হার কমলে অ্যাপে আগে জানানো হবে, আর আগে নেওয়া ডেলিভারিতে তা কখনো প্রযোজ্য হবে না।

        ## ৩. নগদ টাকা
        - ক্রেতার দেওয়া নগদ টাকা অর্গানিক অপশনের। রাইডার সময়মতো তা জমা দেবেন এবং অ্যাপে দেখানো সীমার বেশি নিজের কাছে রাখবেন না।

        ## ৪. ক্ষতি ও নিরাপত্তা
        - দুর্ঘটনা, হারানো বা নষ্ট পণ্যের কথা রাইডার সঙ্গে সঙ্গে অ্যাপে জানাবেন।
        - রাইডারের নিজের দোষে পণ্য বা টাকা হারালে তার দায় রাইডারের।

        ## ৫. চুক্তির সমাপ্তি
        - যেকোনো পক্ষ যেকোনো সময় এই চুক্তি শেষ করতে পারে। তার আগে নগদ টাকা জমা দিতে হবে এবং ওয়ালেটের টাকা পরিশোধ করা হবে।

        ## ৬. আইন
        - এই চুক্তিতে বাংলাদেশের আইন প্রযোজ্য।
        """;
}

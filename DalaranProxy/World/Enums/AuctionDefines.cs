using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DalaranProxy.World.Enums
{
    public enum AuctionHouseAction
    {
        Sell   = 0, // ERR_AUCTION_STARTED
        Cancel = 1, // ERR_AUCTION_REMOVED
        Bid    = 2  // ERR_AUCTION_BID_PLACED
    }

    public enum AuctionHouseError
    {
        Ok                = 0,
        Inventory         = 1,
        InternalError     = 2,  // ERR_AUCTION_DATABASE_ERROR - default
        NotEnoughMoney    = 3,  // ERR_NOT_ENOUGH_MONEY
        ItemNotFound      = 4,  // ERR_ITEM_NOT_FOUND
        HigherBid         = 5,  // ERR_AUCTION_HIGHER_BID
        IncrementBind     = 7,  // ERR_AUCTION_BID_INCREMENT
        CantBidYouAuction = 10, // ERR_AUCTION_BID_OWN
        Restricted        = 13  // ERR_RESTRICTED_ACCOUNT
    }

    public enum AuctionHouseSortOrder
    {
        RequiredLevel = 0,
        Rarity = 1,
        TimeLeft = 3,
        /// <summary>It's not certain</summary>
        ItemLevel = 5,
        Unk_6 = 6,
        Seller = 7,
        CurrentBidTotal = 8,
        /// <summary>It's not certain</summary>
        Name = 9,
        BuyOutPerUnit = 12,
        CurrentBidPerUnit = 13,
        BuyOutTotal = 14,
    }

    public enum AuctionHouseSortDirection : byte
    {
        Ascending = 0,
        Descending = 1,
    }
}

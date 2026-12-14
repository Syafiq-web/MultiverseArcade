namespace MultiverseArcade.Prima
{
    public enum MenuItemType
    {
        Burger = 0,
        Pizza = 1,
        Drink = 2,
        IceCream = 3
    }

    public enum TableState
    {
        Empty = 0,
        CustomerSeated = 1,
        WaitingFood = 2,
        Eating = 3,
        Dirty = 4
    }

    public enum CustomerState
    {
        InQueue = 0,
        WalkingToTable = 1,
        ReadingMenu = 2,
        WaitingWaiter = 3,
        WaitingFood = 4,
        Eating = 5,
        LeavingHappy = 6,
        LeavingAngry = 7
    }
}

using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public Contract DeliveryFor(Station s,int g)
        {
            foreach(var c in jobs)if(c.site==s.id && c.good==g)return c;
            return null;
        }
        // Only a signed order reserves goods or money. The order book itself is a view of Demand().
        int ReserveDelivery(Station site,int bill)
        {
            int funded=Math.Min(bill,site.procurement);
            if(bill>funded && site.owner==Player && !site.Project)AuthorizeInvoice(site,bill-funded);
            site.procurement-=funded;
            reserved[site.owner]+=bill-funded;
            return funded;
        }
        public bool Sign(int station,int good,int amount,int quotedTotal)
        {
            if((uint)station>=sites.Count || (uint)good>=Count || amount<=0)return Say("Проверь параметры поставки");
            var s=sites[station];
            if(s.owner==Player || DeliveryFor(s,good)!=null)return Say("Получатель уже снабжается твоей компанией");
            if(amount>MarketDemand(s,good))return Say("Спрос или бюджет изменились. Обнови предложение");
            if(amount>Capacity/Size[good])return Say("Для одной поставки нужен больший трюм");
            int total=Lot(s,good,amount,false,Player);
            if(total!=quotedTotal)return Say("Цена изменилась. Сверь новую сумму");
            var prices=new int[amount];
            for(int i=0;i<amount;i++)prices[i]=Quote(s,good,false,Player,i);
            var order=new Contract {site=station,good=good,quantity=amount,remaining=amount,
                until=tick+Day,prices=prices,funded=ReserveDelivery(s,total)};
            s.incoming[good]+=amount;
            jobs.Add(order);
            return Say("Контракт · "+s.name+" · "+Name[good]+" × "+amount+" · "+total.ToString("N0")+" кр.",true);
        }

        int DeliverOrder(Station s,int g,int amount)
        {
            var c=DeliveryFor(s,g);
            if(c==null)return 0;
            int n=Math.Min(c.remaining,amount);
            int paid=c.Payment(n);
            reserved[s.owner]-=paid;
            s.incoming[g]-=n;
            c.funded=Math.Max(0,c.funded-paid);
            c.remaining-=n;
            if(c.remaining==0)
            {
                jobs.Remove(c);
                ledger.fulfilled++;
                // Tiny split sales cannot be used to farm standing or cash.
                if(s.manager>=0 && c.quantity*Size[g]>=8)
                    people[s.manager].relation=Clamp(people[s.manager].relation+1,-100,100);
                News("Контракт закрыт · "+s.name+" · "+Name[g]+" × "+c.quantity,s.sector,s.id,s.manager,1);
            }
            return paid;
        }

        public bool ReturnOrder(Contract c)
        {
            if(c==null || !jobs.Remove(c))return false;
            var s=sites[c.site];
            s.incoming[c.good]-=c.remaining;
            s.procurement+=c.funded;
            reserved[s.owner]-=c.Outstanding-c.funded;
            bool late=tick>=c.until;
            if(late || c.quantity!=c.remaining)
            {
                standing[s.owner]=Math.Max(-100,standing[s.owner]-1);
                if(s.manager>=0)people[s.manager].relation=Clamp(people[s.manager].relation-2,-100,100);
            }
            News((late?"Истёк срок поставки · ":"Поставка отменена · ")+Name[c.good]+" × "+c.remaining,s.sector,s.id,s.manager,1);
            return true;
        }

        void Requests()
        {
            for(int i=jobs.Count-1;i>=0;i--)
                if(tick>=jobs[i].until)ReturnOrder(jobs[i]);
        }
    }
}
